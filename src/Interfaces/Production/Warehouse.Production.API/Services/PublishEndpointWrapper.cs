using MassTransit;
using Warehouse.Correlation;
using Warehouse.Infrastructure.Correlation;
using Warehouse.Production.API.Interfaces;
using Warehouse.Production.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.Production.API.Services;

/// <summary>
/// Default <see cref="IPublishEndpointWrapper"/> implementation backed by MassTransit
/// <see cref="IPublishEndpoint"/>. Publishing is fire-and-forget wrapped in try/catch
/// so transport failures do not roll back database transactions.
/// </summary>
public sealed class PublishEndpointWrapper : IPublishEndpointWrapper
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ICorrelationIdAccessor _correlationIdAccessor;
    private readonly ILogger<PublishEndpointWrapper> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public PublishEndpointWrapper(
        IPublishEndpoint publishEndpoint,
        ICorrelationIdAccessor correlationIdAccessor,
        ILogger<PublishEndpointWrapper> logger)
    {
        _publishEndpoint = publishEndpoint;
        _correlationIdAccessor = correlationIdAccessor;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task PublishMaterialConsumedAsync(MaterialConsumption consumption, string moNumber, CancellationToken cancellationToken)
    {
        try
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
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish MaterialConsumedEvent for MO {MoNumber} consumption {ConsumptionId}",
                moNumber, consumption.Id);
        }
    }

    /// <inheritdoc />
    public async Task PublishProductionOutputAsync(ProductionOutput output, string moNumber, CancellationToken cancellationToken)
    {
        try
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
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish ProductionOutputEvent for MO {MoNumber} output {OutputId}",
                moNumber, output.Id);
        }
    }

    /// <inheritdoc />
    public async Task PublishProductionOrderCompletedAsync(ProductionOrder order, decimal actualOutputQuantity, int completedByUserId, CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.PublishWithCorrelationAsync(new ProductionOrderCompletedEvent
            {
                ProductionOrderId = order.Id,
                ProductionOrderNumber = order.MoNumber,
                ParentProductId = order.ParentProductId,
                PlannedOutputQuantity = order.PlannedOutputQuantity,
                ActualOutputQuantity = actualOutputQuantity,
                CompletedByUserId = completedByUserId,
                CompletedAtUtc = order.CompletedAtUtc ?? DateTime.UtcNow
            }, _correlationIdAccessor, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish ProductionOrderCompletedEvent for MO {MoNumber}", order.MoNumber);
        }
    }
}
