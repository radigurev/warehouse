using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.GenericFiltering;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Services;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Inventory.API.Services.Stock;

/// <summary>
/// Implements inventory adjustment operations: create, approve, reject, apply, get, and search.
/// <para>See <see cref="IInventoryAdjustmentService"/>.</para>
/// </summary>
public sealed class InventoryAdjustmentService : BaseEntityService<InventoryDbContext>, IInventoryAdjustmentService
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public InventoryAdjustmentService(
        InventoryDbContext context,
        IMapper mapper,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor)
        : base(context, mapper)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
    }

    /// <inheritdoc />
    public async Task<Result<InventoryAdjustmentDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        InventoryAdjustment? adjustment = await GetAdjustmentWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);

        if (adjustment is null)
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_FOUND", "Inventory adjustment not found.", 404);

        InventoryAdjustmentDetailDto dto = Mapper.Map<InventoryAdjustmentDetailDto>(adjustment);
        return Result<InventoryAdjustmentDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<InventoryAdjustmentDto>>> SearchAsync(
        SearchAdjustmentsRequest request,
        CancellationToken cancellationToken)
    {
        IQueryable<InventoryAdjustment> query = BuildSearchQuery(request);

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        List<InventoryAdjustment> items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<InventoryAdjustmentDto> dtos = Mapper.Map<IReadOnlyList<InventoryAdjustmentDto>>(items);

        PaginatedResponse<InventoryAdjustmentDto> response = new()
        {
            Items = dtos,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result<PaginatedResponse<InventoryAdjustmentDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<InventoryAdjustmentDetailDto>> CreateAsync(
        CreateAdjustmentRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        InventoryAdjustment adjustment = new()
        {
            Reason = request.Reason,
            Notes = request.Notes,
            Status = nameof(AdjustmentStatus.Pending),
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        foreach (CreateAdjustmentLineRequest lineReq in request.Lines)
        {
            decimal expected = await GetCurrentStockAsync(lineReq.ProductId, request.WarehouseId, lineReq.LocationId, cancellationToken).ConfigureAwait(false);

            adjustment.Lines.Add(new InventoryAdjustmentLine
            {
                ProductId = lineReq.ProductId,
                WarehouseId = request.WarehouseId,
                LocationId = lineReq.LocationId,
                ExpectedQuantity = expected,
                ActualQuantity = lineReq.ActualQuantity
            });
        }

        Context.InventoryAdjustments.Add(adjustment);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        InventoryAdjustment? created = await GetAdjustmentWithDetailsAsync(adjustment.Id, cancellationToken).ConfigureAwait(false);
        InventoryAdjustmentDetailDto dto = Mapper.Map<InventoryAdjustmentDetailDto>(created!);
        return Result<InventoryAdjustmentDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<InventoryAdjustmentDetailDto>> ApproveAsync(
        int id,
        ApproveAdjustmentRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        InventoryAdjustment? adjustment = await GetAdjustmentWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);

        if (adjustment is null)
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_FOUND", "Inventory adjustment not found.", 404);

        if (adjustment.Status != nameof(AdjustmentStatus.Pending))
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_PENDING", "Only pending adjustments can be approved.", 409);

        adjustment.Status = nameof(AdjustmentStatus.Approved);
        adjustment.ApprovedAtUtc = DateTime.UtcNow;
        adjustment.ApprovedByUserId = userId;

        if (!string.IsNullOrWhiteSpace(request.Notes))
            adjustment.Notes = $"{adjustment.Notes}\n[Approval] {request.Notes}".Trim();

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        InventoryAdjustmentDetailDto dto = Mapper.Map<InventoryAdjustmentDetailDto>(adjustment);
        return Result<InventoryAdjustmentDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<InventoryAdjustmentDetailDto>> RejectAsync(
        int id,
        RejectAdjustmentRequest request,
        int userId,
        CancellationToken cancellationToken)
    {
        InventoryAdjustment? adjustment = await GetAdjustmentWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);

        if (adjustment is null)
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_FOUND", "Inventory adjustment not found.", 404);

        if (adjustment.Status != nameof(AdjustmentStatus.Pending))
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_PENDING", "Only pending adjustments can be rejected.", 409);

        adjustment.Status = nameof(AdjustmentStatus.Rejected);
        adjustment.RejectedAtUtc = DateTime.UtcNow;
        adjustment.RejectedByUserId = userId;
        adjustment.RejectionReason = request.Notes;

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        InventoryAdjustmentDetailDto dto = Mapper.Map<InventoryAdjustmentDetailDto>(adjustment);
        return Result<InventoryAdjustmentDetailDto>.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<InventoryAdjustmentDetailDto>> ApplyAsync(
        int id,
        int userId,
        CancellationToken cancellationToken)
    {
        InventoryAdjustment? adjustment = await GetAdjustmentWithDetailsAsync(id, cancellationToken).ConfigureAwait(false);

        if (adjustment is null)
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_FOUND", "Inventory adjustment not found.", 404);

        if (adjustment.Status != nameof(AdjustmentStatus.Approved))
            return Result<InventoryAdjustmentDetailDto>.Failure("ADJUSTMENT_NOT_APPROVED", "Only approved adjustments can be applied.", 409);

        await using IDbContextTransaction transaction = await Context.Database
            .BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        Result? stockValidation = await ApplyAdjustmentLinesToStockAsync(adjustment, userId, cancellationToken).ConfigureAwait(false);
        if (stockValidation is not null)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result<InventoryAdjustmentDetailDto>.Failure(stockValidation.ErrorCode!, stockValidation.ErrorMessage!, stockValidation.StatusCode!.Value);
        }

        adjustment.Status = nameof(AdjustmentStatus.Applied);
        adjustment.AppliedAtUtc = DateTime.UtcNow;
        adjustment.AppliedByUserId = userId;

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        await _publishEndpoint.PublishWithCorrelationAsync(new InventoryAdjustmentAppliedEvent
        {
            AdjustmentId = adjustment.Id,
            AppliedByUserId = userId,
            AppliedAt = adjustment.AppliedAtUtc!.Value
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);

        await _publishEndpoint.PublishWithCorrelationAsync(new InventoryEventOccurredEvent
        {
            EventType = "AdjustmentApplied",
            EntityType = "InventoryAdjustment",
            EntityId = adjustment.Id,
            UserId = userId,
            OccurredAtUtc = adjustment.AppliedAtUtc!.Value
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);

        InventoryAdjustmentDetailDto dto = Mapper.Map<InventoryAdjustmentDetailDto>(adjustment);
        return Result<InventoryAdjustmentDetailDto>.Success(dto);
    }

    /// <summary>
    /// Books each line's difference on the stock rows of its product and location, or returns a failure if a total would go negative.
    /// </summary>
    private async Task<Result?> ApplyAdjustmentLinesToStockAsync(
        InventoryAdjustment adjustment,
        int userId,
        CancellationToken cancellationToken)
    {
        bool isStocktakeSourced = adjustment.SourceStocktakeSessionId.HasValue;
        StockMovementReason reasonCode = isStocktakeSourced
            ? StockMovementReason.CountAdjustment
            : StockMovementReason.Adjustment;
        StockMovementReferenceType referenceType = isStocktakeSourced
            ? StockMovementReferenceType.StocktakeSession
            : StockMovementReferenceType.InventoryAdjustment;
        int referenceId = isStocktakeSourced
            ? adjustment.SourceStocktakeSessionId!.Value
            : adjustment.Id;

        foreach (InventoryAdjustmentLine line in adjustment.Lines)
        {
            decimal variance = line.ActualQuantity - line.ExpectedQuantity;
            if (variance == 0) continue;

            List<StockLevel> rows = await LoadStockRowsAsync(line, cancellationToken).ConfigureAwait(false);
            if (rows.Sum(r => r.QuantityOnHand) + variance < 0)
                return Result.Failure("INSUFFICIENT_STOCK", "Applying adjustment would result in negative stock.", 409);

            if (rows.Count == 0)
                rows.Add(AddEmptyStockRow(line));

            foreach ((StockLevel row, decimal change) in SplitVariance(rows, variance))
            {
                row.QuantityOnHand += change;
                row.ModifiedAtUtc = DateTime.UtcNow;
                Context.StockMovements.Add(new StockMovement
                {
                    ProductId = line.ProductId,
                    WarehouseId = line.WarehouseId,
                    LocationId = line.LocationId,
                    BatchId = row.BatchId,
                    Quantity = change,
                    ReasonCode = reasonCode,
                    ReferenceType = referenceType,
                    ReferenceId = referenceId,
                    CreatedAtUtc = DateTime.UtcNow,
                    CreatedByUserId = userId
                });
            }
        }

        return null;
    }

    /// <summary>
    /// Loads all stock rows of a line's product and location, including rows an earlier line has changed or added.
    /// </summary>
    private async Task<List<StockLevel>> LoadStockRowsAsync(InventoryAdjustmentLine line, CancellationToken cancellationToken)
    {
        await Context.StockLevels
            .Include(s => s.Batch)
            .Where(s =>
                s.ProductId == line.ProductId &&
                s.WarehouseId == line.WarehouseId &&
                s.LocationId == line.LocationId)
            .LoadAsync(cancellationToken)
            .ConfigureAwait(false);

        return Context.StockLevels.Local
            .Where(s =>
                s.ProductId == line.ProductId &&
                s.WarehouseId == line.WarehouseId &&
                s.LocationId == line.LocationId)
            .ToList();
    }

    /// <summary>
    /// Adds an empty stock row without a batch for a line's product and location.
    /// </summary>
    private StockLevel AddEmptyStockRow(InventoryAdjustmentLine line)
    {
        StockLevel row = new()
        {
            ProductId = line.ProductId,
            WarehouseId = line.WarehouseId,
            LocationId = line.LocationId,
            QuantityOnHand = 0,
            QuantityReserved = 0
        };
        Context.StockLevels.Add(row);
        return row;
    }

    /// <summary>
    /// Splits a difference over stock rows: a shortage in taking order, a surplus to rows below zero and then the newest batch.
    /// </summary>
    private static Dictionary<StockLevel, decimal> SplitVariance(List<StockLevel> rows, decimal variance)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        IEnumerable<StockLevel> sources = rows.Where(r => variance < 0 ? r.QuantityOnHand > 0 : r.QuantityOnHand < 0);
        Dictionary<StockLevel, decimal> changes = [];
        decimal left = Math.Abs(variance);

        foreach (StockLevel row in sources.InTakingOrder(today))
        {
            decimal share = Math.Min(left, Math.Abs(row.QuantityOnHand));
            if (share == 0)
                break;

            changes[row] = Math.Sign(variance) * share;
            left -= share;
        }

        if (left > 0)
        {
            StockLevel newest = rows
                .OrderByDescending(r => r.Batch?.CreatedAtUtc)
                .ThenByDescending(r => r.BatchId)
                .ThenByDescending(r => r.Id)
                .First();
            changes[newest] = changes.GetValueOrDefault(newest) + left;
        }

        return changes;
    }

    /// <summary>
    /// Gets the total on-hand stock of all batches of a product at a location.
    /// </summary>
    private async Task<decimal> GetCurrentStockAsync(
        int productId,
        int warehouseId,
        int? locationId,
        CancellationToken cancellationToken)
    {
        return await Context.StockLevels
            .Where(s =>
                s.ProductId == productId &&
                s.WarehouseId == warehouseId &&
                s.LocationId == locationId)
            .SumAsync(s => s.QuantityOnHand, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Loads an adjustment with lines including product and location details.
    /// </summary>
    private async Task<InventoryAdjustment?> GetAdjustmentWithDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return await Context.InventoryAdjustments
            .Include(a => a.Lines).ThenInclude(l => l.Product)
            .Include(a => a.Lines).ThenInclude(l => l.Location)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the search query with optional filters.
    /// </summary>
    private IQueryable<InventoryAdjustment> BuildSearchQuery(SearchAdjustmentsRequest request)
    {
        IQueryable<InventoryAdjustment> query = Context.InventoryAdjustments.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(a => a.Status == request.Status);

        if (request.DateFrom.HasValue)
            query = query.Where(a => a.CreatedAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(a => a.CreatedAtUtc <= request.DateTo.Value);

        query = query.ApplyFilter(request.Filter);

        return query;
    }
}
