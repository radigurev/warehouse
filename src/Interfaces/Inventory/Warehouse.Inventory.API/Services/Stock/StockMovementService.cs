using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.GenericFiltering;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.API.Services.Base;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;
using Warehouse.ServiceModel.Responses;

namespace Warehouse.Inventory.API.Services.Stock;

/// <summary>
/// Implements stock movement operations: record and search.
/// <para>See <see cref="IStockMovementService"/>.</para>
/// </summary>
public sealed class StockMovementService : BaseInventoryEntityService, IStockMovementService
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;
    private readonly ILogger<StockMovementService> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public StockMovementService(
        InventoryDbContext context,
        IMapper mapper,
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor,
        ILogger<StockMovementService> logger)
        : base(context, mapper)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<Result<StockMovementDto>> RecordAsync(
        RecordStockMovementRequest request,
        int userId,
        CancellationToken cancellationToken,
        bool allowNegativeStock = false)
    {
        Result<StockMovementDto>? duplicate = await TryGetExistingBySourceEventIdAsync(request.SourceEventId, cancellationToken).ConfigureAwait(false);
        if (duplicate is not null)
            return duplicate;

        Result? validation = await ValidateAsync(request, allowNegativeStock, cancellationToken).ConfigureAwait(false);
        if (validation is not null)
            return Result<StockMovementDto>.Failure(validation.ErrorCode!, validation.ErrorMessage!, validation.StatusCode!.Value);

        StockMovement movement = CreateMovementEntity(request, userId);
        Context.StockMovements.Add(movement);
        await UpdateStockLevelAsync(request, cancellationToken).ConfigureAwait(false);

        try
        {
            await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (IsSourceEventIdUniqueIndexViolation(ex, request.SourceEventId))
        {
            return await HandleSourceEventIdRaceAsync(request.SourceEventId!, cancellationToken).ConfigureAwait(false);
        }

        await PublishRecordedAsync(movement, cancellationToken).ConfigureAwait(false);

        StockMovement? created = await GetMovementWithDetailsAsync(movement.Id, cancellationToken).ConfigureAwait(false);
        StockMovementDto dto = Mapper.Map<StockMovementDto>(created!);
        return Result<StockMovementDto>.Success(dto);
    }

    /// <summary>
    /// Checks the product, its batch, the warehouse and the stock, and returns the first failure or null.
    /// </summary>
    private async Task<Result?> ValidateAsync(
        RecordStockMovementRequest request,
        bool allowNegativeStock,
        CancellationToken cancellationToken)
    {
        bool? requiresBatch = await Context.Products
            .Where(p => p.Id == request.ProductId && !p.IsDeleted)
            .Select(p => (bool?)p.RequiresBatchTracking)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (requiresBatch is null)
            return Result.Failure(InventoryErrorCodes.InvalidProduct, "The specified product does not exist.", 400);

        if (requiresBatch.Value && request.BatchId is null)
            return Result.Failure(CommonErrorCodes.BatchRequired, "This product requires batch tracking. A BatchId must be provided.", 400);

        bool warehouseExists = await Context.Warehouses
            .AnyAsync(w => w.Id == request.WarehouseId && !w.IsDeleted, cancellationToken)
            .ConfigureAwait(false);

        if (!warehouseExists)
            return Result.Failure(InventoryErrorCodes.InvalidWarehouse, "The specified warehouse does not exist.", 400);

        if (allowNegativeStock || request.Quantity >= 0)
            return null;

        decimal available = await Context.StockLevels
            .Where(s =>
                s.ProductId == request.ProductId &&
                s.WarehouseId == request.WarehouseId &&
                s.LocationId == request.LocationId &&
                s.BatchId == request.BatchId)
            .Select(s => s.QuantityOnHand)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return available < Math.Abs(request.Quantity)
            ? Result.Failure(CommonErrorCodes.InsufficientStock, "Insufficient stock for this movement.", 409)
            : null;
    }

    /// <summary>
    /// Looks up an existing movement with the given SourceEventId. Returns a Success result
    /// containing the existing DTO when found, or null when no matching row exists or no
    /// SourceEventId was supplied. See CHG-FEAT-008 §2.5 B15.
    /// </summary>
    private async Task<Result<StockMovementDto>?> TryGetExistingBySourceEventIdAsync(
        string? sourceEventId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourceEventId))
            return null;

        StockMovement? existing = await Context.StockMovements
            .AsNoTracking()
            .Include(m => m.Product)
            .Include(m => m.Warehouse)
            .Include(m => m.Location)
            .FirstOrDefaultAsync(m => m.SourceEventId == sourceEventId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
            return null;

        _logger.LogInformation(
            "Duplicate stock-movement event ignored: SourceEventId={SourceEventId}, StockMovementId={StockMovementId}",
            sourceEventId, existing.Id);

        return Result<StockMovementDto>.Success(Mapper.Map<StockMovementDto>(existing));
    }

    /// <summary>
    /// Determines whether the supplied <see cref="DbUpdateException"/> originated from a
    /// concurrent insert race on the unique filtered SourceEventId index. See CHG-FEAT-008 §2.5 B16.
    /// </summary>
    private static bool IsSourceEventIdUniqueIndexViolation(DbUpdateException ex, string? sourceEventId)
    {
        if (string.IsNullOrWhiteSpace(sourceEventId))
            return false;

        string message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("IX_StockMovement_SourceEventId_Unique", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Handles the unique-index race condition by re-querying the existing winning row
    /// and returning it as a success result. See CHG-FEAT-008 §2.5 B16.
    /// </summary>
    private async Task<Result<StockMovementDto>> HandleSourceEventIdRaceAsync(
        string sourceEventId,
        CancellationToken cancellationToken)
    {
        StockMovement? winner = await Context.StockMovements
            .AsNoTracking()
            .Include(m => m.Product)
            .Include(m => m.Warehouse)
            .Include(m => m.Location)
            .FirstOrDefaultAsync(m => m.SourceEventId == sourceEventId, cancellationToken)
            .ConfigureAwait(false);

        if (winner is null)
        {
            return Result<StockMovementDto>.Failure(
                InventoryErrorCodes.StockMovementRaceLost,
                $"Concurrent SourceEventId={sourceEventId} race lost but no winning row was found on re-query.",
                500);
        }

        _logger.LogInformation(
            "Concurrent redelivery detected: refreshed existing StockMovementId={StockMovementId} for SourceEventId={SourceEventId}",
            winner.Id, sourceEventId);

        return Result<StockMovementDto>.Success(Mapper.Map<StockMovementDto>(winner));
    }

    /// <inheritdoc />
    public async Task PublishRecordedAsync(StockMovement movement, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new StockMovementRecordedEvent
            {
                MovementId = movement.Id,
                ProductId = movement.ProductId,
                WarehouseId = movement.WarehouseId,
                Quantity = movement.Quantity,
                ReasonCode = movement.ReasonCode,
                CreatedByUserId = movement.CreatedByUserId,
                Timestamp = movement.CreatedAtUtc
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);

            await _publishEndpoint.PublishWithCorrelationAsync(new InventoryEventOccurredEvent
            {
                EventType = "StockMovementRecorded",
                EntityType = "StockMovement",
                EntityId = movement.Id,
                UserId = movement.CreatedByUserId,
                OccurredAtUtc = movement.CreatedAtUtc,
                WarehouseName = movement.WarehouseId.ToString(),
                ProductInfo = movement.ProductId.ToString()
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
        }
    }

    /// <inheritdoc />
    public async Task<Result<PaginatedResponse<StockMovementDto>>> SearchAsync(
        SearchStockMovementsRequest request,
        CancellationToken cancellationToken)
    {
        IQueryable<StockMovement> query = BuildSearchQuery(request);

        int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        query = ApplySorting(query, request.SortBy, request.SortDescending);

        List<StockMovement> items = await query
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<StockMovementDto> dtos = Mapper.Map<IReadOnlyList<StockMovementDto>>(items);

        PaginatedResponse<StockMovementDto> response = new()
        {
            Items = dtos,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };

        return Result<PaginatedResponse<StockMovementDto>>.Success(response);
    }

    /// <summary>
    /// Creates the movement entity from the request.
    /// </summary>
    private static StockMovement CreateMovementEntity(RecordStockMovementRequest request, int userId)
    {
        return new StockMovement
        {
            ProductId = request.ProductId,
            WarehouseId = request.WarehouseId,
            LocationId = request.LocationId,
            BatchId = request.BatchId,
            Quantity = request.Quantity,
            ReasonCode = request.ReasonCode,
            ReferenceNumber = request.ReferenceNumber,
            Notes = request.Notes,
            SourceEventId = string.IsNullOrWhiteSpace(request.SourceEventId) ? null : request.SourceEventId,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByUserId = userId
        };
    }

    /// <summary>
    /// Updates or creates the stock level record for the movement.
    /// </summary>
    private async Task UpdateStockLevelAsync(
        RecordStockMovementRequest request,
        CancellationToken cancellationToken)
    {
        StockLevel? stockLevel = await Context.StockLevels
            .FirstOrDefaultAsync(s =>
                s.ProductId == request.ProductId &&
                s.WarehouseId == request.WarehouseId &&
                s.LocationId == request.LocationId &&
                s.BatchId == request.BatchId,
                cancellationToken)
            .ConfigureAwait(false);

        if (stockLevel is null)
        {
            stockLevel = new StockLevel
            {
                ProductId = request.ProductId,
                WarehouseId = request.WarehouseId,
                LocationId = request.LocationId,
                BatchId = request.BatchId,
                QuantityOnHand = request.Quantity,
                QuantityReserved = 0
            };
            Context.StockLevels.Add(stockLevel);
        }
        else
        {
            stockLevel.QuantityOnHand += request.Quantity;
            stockLevel.ModifiedAtUtc = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Loads a movement with product, warehouse, and location details.
    /// </summary>
    private async Task<StockMovement?> GetMovementWithDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return await Context.StockMovements
            .Include(m => m.Product)
            .Include(m => m.Warehouse)
            .Include(m => m.Location)
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the search query with optional filters.
    /// </summary>
    private IQueryable<StockMovement> BuildSearchQuery(SearchStockMovementsRequest request)
    {
        IQueryable<StockMovement> query = Context.StockMovements
            .AsNoTracking()
            .Include(m => m.Product)
            .Include(m => m.Warehouse)
            .Include(m => m.Location);

        if (request.ProductId.HasValue)
            query = query.Where(m => m.ProductId == request.ProductId.Value);

        if (request.WarehouseId.HasValue)
            query = query.Where(m => m.WarehouseId == request.WarehouseId.Value);

        if (request.ReasonCode.HasValue)
            query = query.Where(m => m.ReasonCode == request.ReasonCode.Value);

        if (request.DateFrom.HasValue)
            query = query.Where(m => m.CreatedAtUtc >= request.DateFrom.Value);

        if (request.DateTo.HasValue)
            query = query.Where(m => m.CreatedAtUtc <= request.DateTo.Value);

        query = query.ApplyFilter(request.Filter);

        return query;
    }

    /// <summary>
    /// Applies sorting to the query based on the sort field.
    /// </summary>
    private static IQueryable<StockMovement> ApplySorting(
        IQueryable<StockMovement> query,
        string? sortBy,
        bool sortDescending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "quantity" => sortDescending ? query.OrderByDescending(m => m.Quantity) : query.OrderBy(m => m.Quantity),
            _ => sortDescending ? query.OrderByDescending(m => m.CreatedAtUtc) : query.OrderBy(m => m.CreatedAtUtc)
        };
    }

}
