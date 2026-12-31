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
/// Implements production output recording: validation, persistence, event publish.
/// </summary>
public sealed class ProductionOutputService : BaseEntityService<ProductionDbContext>, IProductionOutputService
{
    private readonly IInventoryClient _inventoryClient;
    private readonly IProductionEventService _eventService;
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductionOutputService(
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
    public async Task<Result<ProductionOutputDto>> RecordAsync(int moId, RecordProductionOutputRequest request, int userId, CancellationToken cancellationToken)
    {
        ProductionOrder? order = await Context.ProductionOrders
            .Include(o => o.Lines)
            .Include(o => o.WorkCenter)
            .FirstOrDefaultAsync(o => o.Id == moId, cancellationToken)
            .ConfigureAwait(false);

        if (order is null)
            return Result<ProductionOutputDto>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);

        if (order.Status != ProductionOrderStatus.InProgress)
            return Result<ProductionOutputDto>.Failure(ProductionErrorCodes.InvalidMoStatusTransition,
                $"Cannot record production output against a production order in {order.Status} status.", 409);

        ProductionOrderLine? line = order.Lines.FirstOrDefault(l => l.Id == request.ProductionOrderLineId);
        if (line is null || line.LineKind != ProductionOrderLineKind.Output)
            return Result<ProductionOutputDto>.Failure(ProductionErrorCodes.InvalidOutputProduct,
                "The specified line is not the output line on this production order.", 400);

        if (line.ProductId != request.ProductId)
            return Result<ProductionOutputDto>.Failure(ProductionErrorCodes.InvalidOutputProduct,
                "The produced product does not match the specified line's product.", 400);

        int warehouseId = request.WarehouseId ?? order.DestinationWarehouseId;

        Result<ProductDetailDto> productResult = await _inventoryClient.GetProductByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false);
        if (!productResult.IsSuccess)
            return Result<ProductionOutputDto>.Failure(productResult.ErrorCode!, productResult.ErrorMessage!, productResult.StatusCode!.Value);

        if (productResult.Value!.RequiresBatchTracking && !request.BatchId.HasValue)
            return Result<ProductionOutputDto>.Failure(ProductionErrorCodes.BatchRequired,
                "A batch ID is required for products with batch tracking enabled.", 400);

        ProductionOutput output = BuildOutput(moId, request, warehouseId, userId);
        Context.ProductionOutputs.Add(output);
        line.ProducedQuantity += request.Quantity;
        await SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await PublishProductionOutputAsync(output, order.MoNumber, cancellationToken).ConfigureAwait(false);

        await _eventService.RecordEventAsync(
            ProductionEventTypes.ProductionOutputRecorded,
            ProductionEntityTypes.ProductionOutput,
            output.Id,
            userId,
            null,
            cancellationToken,
            moNumber: order.MoNumber,
            workCenterName: order.WorkCenter?.Name).ConfigureAwait(false);

        return MapToResult<ProductionOutput, ProductionOutputDto>(output);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProductionOutputDto>>> ListForOrderAsync(int moId, CancellationToken cancellationToken)
    {
        bool exists = await Context.ProductionOrders.AnyAsync(o => o.Id == moId, cancellationToken).ConfigureAwait(false);
        if (!exists)
            return Result<IReadOnlyList<ProductionOutputDto>>.Failure(ProductionErrorCodes.MoNotFound, "Production order not found.", 404);

        List<ProductionOutput> items = await Context.ProductionOutputs
            .AsNoTracking()
            .Where(o => o.ProductionOrderId == moId)
            .OrderByDescending(o => o.ProducedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return MapListToResult<ProductionOutput, ProductionOutputDto>(items);
    }

    /// <summary>
    /// Builds a new production output entity from the request.
    /// </summary>
    private static ProductionOutput BuildOutput(int moId, RecordProductionOutputRequest request, int warehouseId, int userId)
    {
        return new ProductionOutput
        {
            ProductionOrderId = moId,
            ProductionOrderLineId = request.ProductionOrderLineId,
            ProductId = request.ProductId,
            WarehouseId = warehouseId,
            LocationId = request.LocationId,
            BatchId = request.BatchId,
            Quantity = request.Quantity,
            Notes = request.Notes,
            ProducedAtUtc = DateTime.UtcNow,
            ProducedByUserId = userId
        };
    }

    /// <summary>
    /// Publishes the event for a recorded production output.
    /// </summary>
    private async Task PublishProductionOutputAsync(ProductionOutput output, string moNumber, CancellationToken cancellationToken)
    {
        await _publishEndpoint.PublishWithCorrelationAsync(new ProductionOutputEvent
        {
            ProductionOrderId = output.ProductionOrderId,
            ProductionOrderNumber = moNumber,
            ProductionOutputId = output.Id,
            ProductId = output.ProductId,
            WarehouseId = output.WarehouseId,
            LocationId = output.LocationId,
            Quantity = output.Quantity,
            BatchId = output.BatchId,
            ProducedByUserId = output.ProducedByUserId,
            ProducedAtUtc = output.ProducedAtUtc
        }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
    }
}
