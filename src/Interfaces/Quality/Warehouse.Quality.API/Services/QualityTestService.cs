using AutoMapper;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Infrastructure.Sequences;
using Warehouse.Infrastructure.Services;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Evaluation;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Implements quality test definition CRUD and status transitions (SDD-QUAL-001 §2.1).
/// </summary>
public sealed class QualityTestService : BaseEntityService<QualityDbContext>, IQualityTestService
{
    private readonly ISequenceGenerator _sequenceGenerator;
    private readonly IQualityEventService _eventService;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public QualityTestService(
        QualityDbContext context,
        IMapper mapper,
        ISequenceGenerator sequenceGenerator,
        IQualityEventService eventService)
        : base(context, mapper)
    {
        _sequenceGenerator = sequenceGenerator;
        _eventService = eventService;
    }

    /// <inheritdoc />
    public async Task<Result<QualityTestDto>> CreateAsync(CreateQualityTestRequest request, int userId, CancellationToken cancellationToken)
    {
        if (!AcceptanceCriteriaEvaluator.TryValidateCriteria(request.MeasurementKind, request.AcceptanceCriteriaJson, out string? criteriaError))
            return Result<QualityTestDto>.Failure(QualityErrorCodes.InvalidAcceptanceCriteria, criteriaError!, 400);

        string code = string.IsNullOrWhiteSpace(request.Code)
            ? await _sequenceGenerator.NextAsync("QT", cancellationToken).ConfigureAwait(false)
            : request.Code.Trim();

        bool duplicate = await Context.QualityTests
            .AnyAsync(t => t.Code == code && t.Version == 1, cancellationToken)
            .ConfigureAwait(false);
        if (duplicate)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.DuplicateQtCodeVersion, "A quality test with this code and version already exists.", 409);

        QualityTest test = new()
        {
            Code = code,
            Version = 1,
            Name = request.Name,
            Description = request.Description,
            MeasurementKind = request.MeasurementKind,
            UnitOfMeasure = request.UnitOfMeasure,
            AcceptanceCriteriaJson = request.AcceptanceCriteriaJson,
            Status = QualityTestStatus.Draft,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        Context.QualityTests.Add(test);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityTestCreated,
            QualityEntityTypes.QualityTest,
            test.Id, userId, payload: null, cancellationToken,
            qualityTestCode: test.Code).ConfigureAwait(false);

        return MapToResult<QualityTest, QualityTestDto>(test);
    }

    /// <inheritdoc />
    public async Task<Result<QualityTestDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        QualityTest? test = await Context.QualityTests
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            .ConfigureAwait(false);
        if (test is null)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);

        return MapToResult<QualityTest, QualityTestDto>(test);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<QualityTestDto>>> SearchAsync(SearchQualityTestsRequest request, CancellationToken cancellationToken)
    {
        IQueryable<QualityTest> query = BuildSearchQuery(request);
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        query = ApplySorting(query, request.SortBy, request.SortDescending);

        List<QualityTest> items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<QualityTestDto> dtos = Mapper.Map<IReadOnlyList<QualityTestDto>>(items);
        PaginatedResponse<QualityTestDto> response = new()
        {
            Items = dtos, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
        return Result<PaginatedResponse<QualityTestDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<QualityTestDto>> UpdateAsync(int id, UpdateQualityTestRequest request, int userId, CancellationToken cancellationToken)
    {
        QualityTest? test = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);
        if (test is null)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);
        if (test.Status != QualityTestStatus.Draft)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.QtNotEditable, "Quality test can only be edited in Draft status. Create a new version instead.", 409);

        if (!string.IsNullOrEmpty(request.AcceptanceCriteriaJson)
            && !AcceptanceCriteriaEvaluator.TryValidateCriteria(test.MeasurementKind, request.AcceptanceCriteriaJson, out string? criteriaError))
            return Result<QualityTestDto>.Failure(QualityErrorCodes.InvalidAcceptanceCriteria, criteriaError!, 400);

        test.Name = request.Name;
        test.Description = request.Description;
        test.UnitOfMeasure = request.UnitOfMeasure;
        if (!string.IsNullOrEmpty(request.AcceptanceCriteriaJson))
            test.AcceptanceCriteriaJson = request.AcceptanceCriteriaJson;
        test.ModifiedAtUtc = DateTime.UtcNow;
        test.ModifiedByUserId = userId;

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityTestUpdated,
            QualityEntityTypes.QualityTest,
            test.Id, userId, payload: null, cancellationToken,
            qualityTestCode: test.Code).ConfigureAwait(false);

        return MapToResult<QualityTest, QualityTestDto>(test);
    }

    /// <inheritdoc />
    public async Task<Result<QualityTestDto>> ActivateAsync(int id, int userId, CancellationToken cancellationToken)
    {
        QualityTest? test = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);
        if (test is null)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);
        if (test.Status != QualityTestStatus.Draft)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.InvalidQtStatusTransition, $"Cannot transition quality test from {test.Status} to Active.", 409);

        if (!AcceptanceCriteriaEvaluator.TryValidateCriteria(test.MeasurementKind, test.AcceptanceCriteriaJson, out string? criteriaError))
            return Result<QualityTestDto>.Failure(QualityErrorCodes.InvalidAcceptanceCriteria, criteriaError!, 409);

        test.Status = QualityTestStatus.Active;
        test.ActivatedAtUtc = DateTime.UtcNow;
        test.ActivatedByUserId = userId;
        test.ModifiedAtUtc = DateTime.UtcNow;
        test.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityTestActivated,
            QualityEntityTypes.QualityTest,
            test.Id, userId, payload: null, cancellationToken,
            qualityTestCode: test.Code).ConfigureAwait(false);

        return MapToResult<QualityTest, QualityTestDto>(test);
    }

    /// <inheritdoc />
    public async Task<Result<QualityTestDto>> RetireAsync(int id, int userId, CancellationToken cancellationToken)
    {
        QualityTest? test = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);
        if (test is null)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);
        if (test.Status == QualityTestStatus.Retired)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.InvalidQtStatusTransition, $"Cannot transition quality test from {test.Status} to Retired.", 409);

        test.Status = QualityTestStatus.Retired;
        test.RetiredAtUtc = DateTime.UtcNow;
        test.RetiredByUserId = userId;
        test.ModifiedAtUtc = DateTime.UtcNow;
        test.ModifiedByUserId = userId;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityTestRetired,
            QualityEntityTypes.QualityTest,
            test.Id, userId, payload: null, cancellationToken,
            qualityTestCode: test.Code).ConfigureAwait(false);

        return MapToResult<QualityTest, QualityTestDto>(test);
    }

    /// <inheritdoc />
    public async Task<Result<QualityTestDto>> CreateNewVersionAsync(int id, int userId, CancellationToken cancellationToken)
    {
        QualityTest? source = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);
        if (source is null)
            return Result<QualityTestDto>.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);

        int maxVersion = await Context.QualityTests
            .Where(t => t.Code == source.Code)
            .MaxAsync(t => (int?)t.Version, cancellationToken)
            .ConfigureAwait(false) ?? source.Version;

        QualityTest newVersion = new()
        {
            Code = source.Code,
            Version = maxVersion + 1,
            Name = source.Name,
            Description = source.Description,
            MeasurementKind = source.MeasurementKind,
            UnitOfMeasure = source.UnitOfMeasure,
            AcceptanceCriteriaJson = AcceptanceCriteriaEvaluator.EmptyPayloadForKind(source.MeasurementKind),
            Status = QualityTestStatus.Draft,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        Context.QualityTests.Add(newVersion);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityTestNewVersionCreated,
            QualityEntityTypes.QualityTest,
            newVersion.Id, userId, payload: null, cancellationToken,
            qualityTestCode: newVersion.Code).ConfigureAwait(false);

        return MapToResult<QualityTest, QualityTestDto>(newVersion);
    }

    /// <inheritdoc />
    public async Task<Result> DeleteAsync(int id, int userId, CancellationToken cancellationToken)
    {
        QualityTest? test = await Context.QualityTests.FirstOrDefaultAsync(t => t.Id == id, cancellationToken).ConfigureAwait(false);
        if (test is null)
            return Result.Failure(QualityErrorCodes.QtNotFound, "Quality test not found.", 404);
        if (test.Status != QualityTestStatus.Draft)
            return Result.Failure(QualityErrorCodes.QtNotEditable, "Only Draft quality tests can be deleted.", 409);

        bool referenced = await Context.InspectionLines.AnyAsync(l => l.QualityTestId == id, cancellationToken).ConfigureAwait(false);
        if (referenced)
            return Result.Failure(QualityErrorCodes.QtNotEditable, "Quality test is referenced by one or more inspection lines and cannot be deleted.", 409);

        Context.QualityTests.Remove(test);
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <summary>
    /// Builds the quality-test search query with optional filters applied.
    /// </summary>
    private IQueryable<QualityTest> BuildSearchQuery(SearchQualityTestsRequest request)
    {
        IQueryable<QualityTest> query = Context.QualityTests.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Code))
            query = query.Where(t => t.Code.StartsWith(request.Code));

        if (!string.IsNullOrWhiteSpace(request.Name))
            query = query.Where(t => t.Name.Contains(request.Name));

        if (!string.IsNullOrWhiteSpace(request.MeasurementKind))
            query = query.Where(t => t.MeasurementKind == request.MeasurementKind);

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(t => t.Status == request.Status);

        if (request.ActiveOnly == true)
            query = query.Where(t => t.Status == QualityTestStatus.Active);

        return query;
    }

    /// <summary>
    /// Applies sorting to a quality-test query.
    /// </summary>
    private static IQueryable<QualityTest> ApplySorting(IQueryable<QualityTest> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "name" => sortDescending ? query.OrderByDescending(t => t.Name) : query.OrderBy(t => t.Name),
            "version" => sortDescending ? query.OrderByDescending(t => t.Version) : query.OrderBy(t => t.Version),
            "createdatutc" => sortDescending ? query.OrderByDescending(t => t.CreatedAtUtc) : query.OrderBy(t => t.CreatedAtUtc),
            _ => sortDescending ? query.OrderByDescending(t => t.Code) : query.OrderBy(t => t.Code)
        };
    }
}
