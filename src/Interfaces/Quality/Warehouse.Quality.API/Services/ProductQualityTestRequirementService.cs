using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Services;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Implements per-product quality-test requirement management
/// (CHG-FEAT-010, SDD-QUAL-001 §2.2.4).
/// </summary>
public sealed class ProductQualityTestRequirementService : BaseEntityService<QualityDbContext>, IProductQualityTestRequirementService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly IQualityEventService _eventService;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductQualityTestRequirementService(
        QualityDbContext context,
        IMapper mapper,
        IInventoryClient inventoryClient,
        IQualityEventService eventService)
        : base(context, mapper)
    {
        _inventoryClient = inventoryClient;
        _eventService = eventService;
    }

    /// <inheritdoc />
    public async Task<Result<ProductQualityTestRequirementDto>> LinkAsync(
        int productId,
        LinkProductQualityTestRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        if (productId <= 0)
            return Result<ProductQualityTestRequirementDto>.Failure(
                QualityErrorCodes.InvalidInputProduct, $"Product {productId} does not exist or is inactive.", 400);

        if (!QualityTestRequirementScope.IsValid(request.RequiredOn))
            return Result<ProductQualityTestRequirementDto>.Failure(
                QualityErrorCodes.InvalidQtRequirementScope,
                "requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.", 400);

        Result<ProductDetailDto> productResult = await _inventoryClient
            .GetProductByIdAsync(productId, cancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
            return TranslateProductLookupFailure(productResult);

        Result<QualityTest> testResult = await ResolveActiveQualityTestAsync(request.QualityTestId, cancellationToken).ConfigureAwait(false);
        if (!testResult.IsSuccess)
            return Result<ProductQualityTestRequirementDto>.Failure(
                testResult.ErrorCode!, testResult.ErrorMessage!, testResult.StatusCode!.Value);

        return await UpsertRequirementAsync(productId, testResult.Value!, request.RequiredOn, userId, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<Result> UnlinkAsync(
        int productId,
        int qualityTestId,
        int userId,
        CancellationToken cancellationToken)
    {
        ProductQualityTestRequirement? row = await Context.ProductQualityTestRequirements
            .Include(r => r.QualityTest)
            .FirstOrDefaultAsync(r => r.ProductId == productId && r.QualityTestId == qualityTestId && r.IsActive, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
            return Result.Failure(
                QualityErrorCodes.ProductTestRequirementNotFound,
                $"No active requirement linking product {productId} to quality test {qualityTestId} was found.",
                404);

        row.IsActive = false;
        row.DeactivatedAtUtc = DateTime.UtcNow;
        row.DeactivatedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.RequirementUnlinked,
            QualityEntityTypes.ProductQualityTestRequirement,
            row.Id, userId, payload: null, cancellationToken,
            qualityTestCode: row.QualityTest.Code).ConfigureAwait(false);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProductQualityTestRequirementDto>>> ListAsync(
        int productId,
        bool includeInactive,
        string? requiredOn,
        CancellationToken cancellationToken)
    {
        if (requiredOn is not null && !QualityTestRequirementScope.IsValid(requiredOn))
            return Result<IReadOnlyList<ProductQualityTestRequirementDto>>.Failure(
                QualityErrorCodes.InvalidQtRequirementScope,
                "requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.", 400);

        IQueryable<ProductQualityTestRequirement> query = Context.ProductQualityTestRequirements
            .AsNoTracking()
            .Include(r => r.QualityTest)
            .Where(r => r.ProductId == productId);

        if (!includeInactive)
            query = query.Where(r => r.IsActive);

        if (requiredOn is not null)
            query = query.Where(r => r.RequiredOn == requiredOn || r.RequiredOn == QualityTestRequirementScope.Both);

        List<ProductQualityTestRequirement> rows = await query
            .OrderBy(r => r.QualityTest.Code)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<ProductQualityTestRequirementDto> dtos =
            Mapper.Map<IReadOnlyList<ProductQualityTestRequirementDto>>(rows);
        return Result<IReadOnlyList<ProductQualityTestRequirementDto>>.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<int>> BulkLinkAsync(
        BulkLinkProductQualityTestsRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        if (!QualityTestRequirementScope.IsValid(request.RequiredOn))
            return Result<int>.Failure(
                QualityErrorCodes.InvalidQtRequirementScope,
                "requiredOn must be one of: GoodsReceipt, ProductionOutput, Both.", 400);

        int[] testIds = request.QualityTestIds.Distinct().ToArray();
        int[] productIds = request.ProductIds.Distinct().ToArray();

        IReadOnlyList<int> activeTestIds = await Context.QualityTests
            .Where(t => testIds.Contains(t.Id) && t.Status == QualityTestStatus.Active)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        if (activeTestIds.Count == 0)
            return Result<int>.Success(0);

        HashSet<(int ProductId, int QualityTestId)> existing = await LoadExistingActivePairsAsync(productIds, activeTestIds, cancellationToken).ConfigureAwait(false);
        int inserted = AppendNewActiveRows(productIds, activeTestIds, request.RequiredOn, userId, existing);

        if (inserted > 0)
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result<int>.Success(inserted);
    }

    /// <summary>
    /// Loads the existing active <c>(ProductId, QualityTestId)</c> pairs for the
    /// supplied product and test universes.
    /// </summary>
    private async Task<HashSet<(int ProductId, int QualityTestId)>> LoadExistingActivePairsAsync(
        IReadOnlyList<int> productIds,
        IReadOnlyList<int> testIds,
        CancellationToken cancellationToken)
    {
        List<ProductQualityTestRequirement> existingRows = await Context.ProductQualityTestRequirements
            .Where(r => productIds.Contains(r.ProductId) && testIds.Contains(r.QualityTestId) && r.IsActive)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        HashSet<(int ProductId, int QualityTestId)> set = new();
        foreach (ProductQualityTestRequirement row in existingRows)
            set.Add((row.ProductId, row.QualityTestId));
        return set;
    }

    /// <summary>
    /// Appends new <see cref="ProductQualityTestRequirement"/> rows to the change tracker
    /// for every (product, test) pair not already present in <paramref name="existing"/>.
    /// Returns the count appended.
    /// </summary>
    private int AppendNewActiveRows(
        IReadOnlyList<int> productIds,
        IReadOnlyList<int> activeTestIds,
        string requiredOn,
        int userId,
        HashSet<(int ProductId, int QualityTestId)> existing)
    {
        int inserted = 0;
        DateTime now = DateTime.UtcNow;
        foreach (int productId in productIds)
        {
            foreach (int testId in activeTestIds)
            {
                if (existing.Contains((productId, testId)))
                    continue;

                Context.ProductQualityTestRequirements.Add(new ProductQualityTestRequirement
                {
                    ProductId = productId,
                    QualityTestId = testId,
                    RequiredOn = requiredOn,
                    IsActive = true,
                    CreatedAtUtc = now,
                    CreatedByUserId = userId
                });
                inserted++;
            }
        }
        return inserted;
    }

    /// <summary>
    /// Loads the supplied quality test and asserts its <c>Status == Active</c>.
    /// </summary>
    private async Task<Result<QualityTest>> ResolveActiveQualityTestAsync(int qualityTestId, CancellationToken cancellationToken)
    {
        QualityTest? test = await Context.QualityTests
            .FirstOrDefaultAsync(t => t.Id == qualityTestId, cancellationToken)
            .ConfigureAwait(false);
        if (test is null)
            return Result<QualityTest>.Failure(QualityErrorCodes.QtNotFound, $"Quality test {qualityTestId} not found.", 404);
        if (test.Status != QualityTestStatus.Active)
            return Result<QualityTest>.Failure(
                QualityErrorCodes.QtNotActiveForRequirement,
                $"Quality test {qualityTestId} is in status '{test.Status}' and cannot be linked to a product. Only Active tests may be required.",
                409);
        return Result<QualityTest>.Success(test);
    }

    /// <summary>
    /// Translates an Inventory product-lookup failure to an outbound result. A 404 from
    /// Inventory becomes a 400 <c>INVALID_INPUT_PRODUCT</c>; transient failures bubble
    /// through with the original code and status.
    /// </summary>
    private static Result<ProductQualityTestRequirementDto> TranslateProductLookupFailure(Result<ProductDetailDto> productResult)
    {
        if (productResult.StatusCode == 404)
            return Result<ProductQualityTestRequirementDto>.Failure(
                QualityErrorCodes.InvalidInputProduct,
                productResult.ErrorMessage!,
                400);
        return Result<ProductQualityTestRequirementDto>.Failure(
            productResult.ErrorCode!, productResult.ErrorMessage!, productResult.StatusCode!.Value);
    }

    /// <summary>
    /// Inserts a fresh requirement row, or re-activates a previously soft-deleted row
    /// in place, then publishes the appropriate quality event.
    /// </summary>
    private async Task<Result<ProductQualityTestRequirementDto>> UpsertRequirementAsync(
        int productId,
        QualityTest test,
        string requiredOn,
        int userId,
        CancellationToken cancellationToken)
    {
        ProductQualityTestRequirement? existing = await Context.ProductQualityTestRequirements
            .FirstOrDefaultAsync(r => r.ProductId == productId && r.QualityTestId == test.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is { IsActive: true })
            return Result<ProductQualityTestRequirementDto>.Failure(
                QualityErrorCodes.DuplicateProductTestRequirement,
                $"A requirement linking product {productId} to quality test {test.Id} already exists. Unlink first to change scope.",
                409);

        ProductQualityTestRequirement row = existing ?? new ProductQualityTestRequirement
        {
            ProductId = productId,
            QualityTestId = test.Id,
            RequiredOn = requiredOn
        };

        bool isReactivation = existing is not null;
        row.RequiredOn = requiredOn;
        row.IsActive = true;
        row.CreatedAtUtc = DateTime.UtcNow;
        row.CreatedByUserId = userId;
        row.DeactivatedAtUtc = null;
        row.DeactivatedByUserId = null;

        if (!isReactivation)
            Context.ProductQualityTestRequirements.Add(row);

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        row.QualityTest = test;

        await _eventService.RecordEventAsync(
            QualityEventTypes.RequirementLinked,
            QualityEntityTypes.ProductQualityTestRequirement,
            row.Id, userId, payload: null, cancellationToken,
            qualityTestCode: test.Code).ConfigureAwait(false);

        ProductQualityTestRequirementDto dto = Mapper.Map<ProductQualityTestRequirementDto>(row);
        int statusCode = isReactivation ? 200 : 201;
        return Result<ProductQualityTestRequirementDto>.Success(dto, statusCode);
    }
}
