using AutoMapper;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Infrastructure.Services;
using Warehouse.Production.API.Constants;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.DBModel;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.DTOs.Production;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Production;

namespace Warehouse.Production.API.Services;

/// <summary>
/// Implements material consumption recording: validation, persistence, event publish.
/// </summary>
public sealed class MaterialConsumptionService : BaseEntityService<ProductionDbContext>, IMaterialConsumptionService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly IProductionEventService _eventService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public MaterialConsumptionService(
        ProductionDbContext context,
        IMapper mapper,
        IInventoryClient inventoryClient,
        IProductionEventService eventService,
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
    public async Task<Result<MaterialConsumptionDto>> RecordAsync(int moId, RecordMaterialConsumptionRequest request, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await Context.ProductionOrders
            .Include(o => o.Lines)
            .Include(o => o.WorkCenter)
            .FirstOrDefaultAsync(o => o.Id == moId, cancellationToken)
            .ConfigureAwait(false);

        if (order is null)
            return Result<MaterialConsumptionDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);

        if (order.Status != ProductionOrderStatus.Released && order.Status != ProductionOrderStatus.InProgress)
            return Result<MaterialConsumptionDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition,
                $"Cannot record consumption against a production order in {order.Status} status.", 409);

        ProductionOrderLine? line = order.Lines.FirstOrDefault(l => l.Id == request.ProductionOrderLineId);
        if (line is null || line.LineKind != ProductionOrderLineKind.Input)
            return Result<MaterialConsumptionDto>.Failure(ProductionErrorCodes.InvalidInputProduct,
                "The specified line is not an input line on this production order.", 400);

        if (line.ProductId != request.ProductId)
            return Result<MaterialConsumptionDto>.Failure(ProductionErrorCodes.InvalidInputProduct,
                "The consumed product does not match the specified line's product.", 400);

        int warehouseId = request.WarehouseId ?? order.DestinationWarehouseId;

        Result<ProductDetailDto> productResult = await _inventoryClient.GetProductByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
            return Result<MaterialConsumptionDto>.Failure(productResult.ErrorCode!, productResult.ErrorMessage!, productResult.StatusCode!.Value);

        if (productResult.Value!.RequiresBatchTracking && !request.BatchId.HasValue)
            return Result<MaterialConsumptionDto>.Failure(ProductionErrorCodes.BatchRequired,
                "A batch ID is required for products with batch tracking enabled.", 400);

        Result<StockAvailabilityResponse> stockResult = await _inventoryClient.GetAvailableStockAsync(warehouseId, request.ProductId, cancellationToken).ConfigureAwait(false);
        if (!stockResult.IsSuccess)
            return Result<MaterialConsumptionDto>.Failure(stockResult.ErrorCode!, stockResult.ErrorMessage!, stockResult.StatusCode!.Value);

        if (stockResult.Value!.TotalAvailableQuantity < request.Quantity)
            return Result<MaterialConsumptionDto>.Failure(
                ProductionErrorCodes.InsufficientInputStock,
                $"Insufficient stock for product {request.ProductId} at warehouse {warehouseId}: requested {request.Quantity}, available {stockResult.Value.TotalAvailableQuantity}.",
                409);

        MaterialConsumption consumption = BuildConsumption(moId, request, warehouseId, userId);
        Context.MaterialConsumptions.Add(consumption);

        line.ConsumedQuantity += request.Quantity;

        if (order.Status == ProductionOrderStatus.Released)
        {
            order.Status = ProductionOrderStatus.InProgress;
            order.StartedAtUtc = DateTime.UtcNow;
            order.StartedByUserId = userId;
            order.ModifiedAtUtc = DateTime.UtcNow;
            order.ModifiedByUserId = userId;
        }

        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await PublishMaterialConsumedAsync(consumption, order.MoNumber, cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.MaterialConsumed,
            ProductionEntityTypes.MaterialConsumption,
            consumption.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return MapToResult<MaterialConsumption, MaterialConsumptionDto>(consumption);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<MaterialConsumptionDto>>> ListForOrderAsync(int moId, CancellationToken cancellationToken)
    {
        bool exists = await Context.ProductionOrders.AnyAsync(o => o.Id == moId, cancellationToken).ConfigureAwait(false);
        if (!exists)
            return Result<IReadOnlyList<MaterialConsumptionDto>>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);

        List<MaterialConsumption> items = await Context.MaterialConsumptions
            .AsNoTracking()
            .Where(c => c.ProductionOrderId == moId)
            .OrderByDescending(c => c.ConsumedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return MapListToResult<MaterialConsumption, MaterialConsumptionDto>(items);
    }

    /// <summary>
    /// Builds a new material consumption entity from the request.
    /// </summary>
    private static MaterialConsumption BuildConsumption(int moId, RecordMaterialConsumptionRequest request, int warehouseId, int userId)
    {
        return new MaterialConsumption
        {
            ProductionOrderId = moId,
            ProductionOrderLineId = request.ProductionOrderLineId,
            ProductId = request.ProductId,
            WarehouseId = warehouseId,
            LocationId = request.LocationId,
            BatchId = request.BatchId,
            Quantity = request.Quantity,
            Notes = request.Notes,
            ConsumedAtUtc = DateTime.UtcNow,
            ConsumedByUserId = userId
        };
    }

    /// <summary>
    /// Publishes the event for a recorded material consumption.
    /// </summary>
    private async Task PublishMaterialConsumedAsync(MaterialConsumption consumption, string moNumber, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new MaterialConsumedEvent
        {
            ProductionOrderId = consumption.ProductionOrderId,
            ProductionOrderNumber = moNumber,
            MaterialConsumptionId = consumption.Id,
            ProductId = consumption.ProductId,
            WarehouseId = consumption.WarehouseId,
            LocationId = consumption.LocationId,
            Quantity = consumption.Quantity,
            BatchId = consumption.BatchId,
            ConsumedByUserId = consumption.ConsumedByUserId,
            ConsumedAtUtc = consumption.ConsumedAtUtc
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }
}
