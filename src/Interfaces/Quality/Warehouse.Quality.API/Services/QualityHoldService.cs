using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Services;
using Warehouse.Quality.API.Constants;
using Warehouse.Quality.API.Interfaces;
using Warehouse.Quality.DBModel;
using Warehouse.Quality.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Quality;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Quality;
using Warehouse.ServiceModel.Responses;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Quality.API.Services;

/// <summary>
/// Implements quality hold place/release/search operations.
/// </summary>
public sealed class QualityHoldService : BaseEntityService<QualityDbContext>, IQualityHoldService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly IQualityEventService _eventService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public QualityHoldService(
        QualityDbContext context,
        IMapper mapper,
        IInventoryClient inventoryClient,
        IQualityEventService eventService,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor)
        : base(context, mapper)
    {
        _inventoryClient = inventoryClient;
        _eventService = eventService;
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
    }

    /// <inheritdoc />
    public async Task<Result<QualityHoldDto>> PlaceAsync(PlaceQualityHoldRequest request, int userId, CancellationToken cancellationToken)
    {
        Result<WarehouseDetailDto> warehouseResult = await _inventoryClient.GetWarehouseByIdAsync(request.WarehouseId, cancellationToken).ConfigureAwait(false);
        if (!warehouseResult.IsSuccess)
            return Result<QualityHoldDto>.Failure(warehouseResult.ErrorCode!, warehouseResult.ErrorMessage!, warehouseResult.StatusCode!.Value);

        Result<ProductDetailDto> productResult = await _inventoryClient.GetProductByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
            return Result<QualityHoldDto>.Failure(productResult.ErrorCode!, productResult.ErrorMessage!, productResult.StatusCode!.Value);

        Result<BatchDto> batchResult = await _inventoryClient.GetBatchByIdAsync(request.BatchId, cancellationToken).ConfigureAwait(false);
        if (!batchResult.IsSuccess)
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.InvalidBatch, $"Batch {request.BatchId} does not exist.", 400);
        if (batchResult.Value!.ProductId != request.ProductId)
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.InvalidBatch, $"Batch {request.BatchId} does not belong to product {request.ProductId}.", 400);

        if (request.LocationId.HasValue)
        {
            Result<StorageLocationDto> locationResult = await _inventoryClient.GetLocationByIdAsync(request.LocationId.Value, cancellationToken).ConfigureAwait(false);
            if (!locationResult.IsSuccess)
                return Result<QualityHoldDto>.Failure(QualityErrorCodes.InvalidLocation, $"Storage location {request.LocationId.Value} does not exist.", 400);
            if (locationResult.Value!.WarehouseId != request.WarehouseId)
                return Result<QualityHoldDto>.Failure(QualityErrorCodes.InvalidLocation, $"Storage location {request.LocationId.Value} does not belong to warehouse {request.WarehouseId}.", 400);
        }

        if (request.InspectionOrderId.HasValue)
        {
            bool orderExists = await Context.InspectionOrders.AnyAsync(o => o.Id == request.InspectionOrderId.Value, cancellationToken).ConfigureAwait(false);
            if (!orderExists)
                return Result<QualityHoldDto>.Failure(QualityErrorCodes.InspectionOrderNotFound, "Inspection order not found.", 404);
        }

        bool duplicate = await Context.QualityHolds.AnyAsync(h =>
            h.ProductId == request.ProductId
            && h.BatchId == request.BatchId
            && h.WarehouseId == request.WarehouseId
            && h.LocationId == request.LocationId
            && h.Status == QualityHoldStatus.Active, cancellationToken).ConfigureAwait(false);
        if (duplicate)
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.DuplicateActiveHold, "An active hold already exists for this product, batch, warehouse, and location.", 409);

        QualityHold hold = BuildHold(request, userId);
        Context.QualityHolds.Add(hold);
        try
        {
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.DuplicateActiveHold, "An active hold already exists for this product, batch, warehouse, and location.", 409);
        }

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityHoldPlaced, QualityEntityTypes.QualityHold,
            hold.Id, userId, payload: null, cancellationToken).ConfigureAwait(false);

        await PublishHoldPlacedAsync(hold, cancellationToken).ConfigureAwait(false);

        return MapToResult<QualityHold, QualityHoldDto>(hold);
    }

    /// <inheritdoc />
    public async Task<Result<QualityHoldDto>> ReleaseAsync(int id, ReleaseQualityHoldRequest request, int userId, CancellationToken cancellationToken)
    {
        QualityHold? hold = await Context.QualityHolds.FirstOrDefaultAsync(h => h.Id == id, cancellationToken).ConfigureAwait(false);
        if (hold is null)
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.HoldNotFound, "Quality hold not found.", 404);
        if (hold.Status != QualityHoldStatus.Active)
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.InvalidHoldStatusTransition, $"Cannot transition hold from {hold.Status} to Released.", 409);

        hold.Status = QualityHoldStatus.Released;
        hold.ReleasedAtUtc = DateTime.UtcNow;
        hold.ReleasedByUserId = userId;
        hold.ReleaseReason = request.ReleaseReason;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            QualityEventTypes.QualityHoldReleased, QualityEntityTypes.QualityHold,
            hold.Id, userId, payload: null, cancellationToken).ConfigureAwait(false);

        await PublishHoldReleasedAsync(hold, cancellationToken).ConfigureAwait(false);

        return MapToResult<QualityHold, QualityHoldDto>(hold);
    }

    /// <inheritdoc />
    public async Task<Result<QualityHoldDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        QualityHold? hold = await Context.QualityHolds.FirstOrDefaultAsync(h => h.Id == id, cancellationToken).ConfigureAwait(false);
        if (hold is null)
            return Result<QualityHoldDto>.Failure(QualityErrorCodes.HoldNotFound, "Quality hold not found.", 404);
        return MapToResult<QualityHold, QualityHoldDto>(hold);
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<QualityHoldDto>>> SearchAsync(SearchQualityHoldsRequest request, CancellationToken cancellationToken)
    {
        IQueryable<QualityHold> query = BuildSearchQuery(request);
        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        List<QualityHold> items = await query
            .OrderByDescending(h => h.PlacedAtUtc)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<QualityHoldDto> dtos = Mapper.Map<IReadOnlyList<QualityHoldDto>>(items);
        PaginatedResponse<QualityHoldDto> response = new()
        {
            Items = dtos, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
        return Result<PaginatedResponse<QualityHoldDto>>.Success(response);
    }

    /// <inheritdoc />
    public async Task<Result<ActiveHoldsResponse>> GetActiveHoldsAsync(int warehouseId, int productId, CancellationToken cancellationToken)
    {
        List<QualityHold> rows = await Context.QualityHolds
            .AsNoTracking()
            .Where(h => h.ProductId == productId
                && h.Status == QualityHoldStatus.Active
                && h.WarehouseId == warehouseId)
            .OrderByDescending(h => h.PlacedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<ActiveHoldSummary> summaries = Mapper.Map<IReadOnlyList<ActiveHoldSummary>>(rows);

        ActiveHoldsResponse response = new()
        {
            WarehouseId = warehouseId,
            ProductId = productId,
            HasActiveHold = summaries.Count > 0,
            ActiveHoldCount = summaries.Count,
            Holds = summaries
        };

        return Result<ActiveHoldsResponse>.Success(response);
    }

    /// <summary>
    /// Builds a new active QualityHold entity from the supplied request.
    /// </summary>
    private static QualityHold BuildHold(PlaceQualityHoldRequest request, int userId)
    {
        return new QualityHold
        {
            ProductId = request.ProductId,
            BatchId = request.BatchId,
            WarehouseId = request.WarehouseId,
            LocationId = request.LocationId,
            Reason = request.Reason,
            InspectionOrderId = request.InspectionOrderId,
            Notes = request.Notes,
            Status = QualityHoldStatus.Active,
            PlacedAtUtc = DateTime.UtcNow,
            PlacedByUserId = userId
        };
    }

    /// <summary>
    /// Builds the quality-hold search query with optional filters applied.
    /// </summary>
    private IQueryable<QualityHold> BuildSearchQuery(SearchQualityHoldsRequest request)
    {
        IQueryable<QualityHold> query = Context.QualityHolds.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(h => h.Status == request.Status);

        if (request.ProductId.HasValue)
            query = query.Where(h => h.ProductId == request.ProductId.Value);

        if (request.BatchId.HasValue)
            query = query.Where(h => h.BatchId == request.BatchId.Value);

        if (request.WarehouseId.HasValue)
            query = query.Where(h => h.WarehouseId == request.WarehouseId.Value);

        if (request.LocationId.HasValue)
            query = query.Where(h => h.LocationId == request.LocationId.Value);

        if (request.InspectionOrderId.HasValue)
            query = query.Where(h => h.InspectionOrderId == request.InspectionOrderId.Value);

        if (request.PlacedByUserId.HasValue)
            query = query.Where(h => h.PlacedByUserId == request.PlacedByUserId.Value);

        if (request.PlacedFrom.HasValue)
            query = query.Where(h => h.PlacedAtUtc >= request.PlacedFrom.Value);

        if (request.PlacedTo.HasValue)
            query = query.Where(h => h.PlacedAtUtc <= request.PlacedTo.Value);

        return query;
    }

    /// <summary>
    /// Publishes the event for a placed quality hold.
    /// </summary>
    private async Task PublishHoldPlacedAsync(QualityHold hold, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new QualityHoldPlacedEvent
        {
            QualityHoldId = hold.Id,
            ProductId = hold.ProductId,
            BatchId = hold.BatchId,
            WarehouseId = hold.WarehouseId,
            LocationId = hold.LocationId,
            Reason = hold.Reason,
            InspectionOrderId = hold.InspectionOrderId,
            PlacedByUserId = hold.PlacedByUserId,
            PlacedAtUtc = hold.PlacedAtUtc
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Publishes the event for a released quality hold.
    /// </summary>
    private async Task PublishHoldReleasedAsync(QualityHold hold, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new QualityHoldReleasedEvent
        {
            QualityHoldId = hold.Id,
            ProductId = hold.ProductId,
            BatchId = hold.BatchId,
            WarehouseId = hold.WarehouseId,
            LocationId = hold.LocationId,
            Reason = hold.Reason,
            InspectionOrderId = hold.InspectionOrderId,
            PlacedByUserId = hold.PlacedByUserId,
            PlacedAtUtc = hold.PlacedAtUtc,
            ReleasedByUserId = hold.ReleasedByUserId ?? 0,
            ReleasedAtUtc = hold.ReleasedAtUtc ?? DateTime.UtcNow,
            ReleaseReason = hold.ReleaseReason
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }
}
