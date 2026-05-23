using MassTransit;
using Microsoft.Extensions.Logging;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Consumers;

/// <summary>
/// Consumes <see cref="ProductionOutputEvent"/> published by Production.API and records
/// a positive <c>StockMovement</c> via <see cref="IStockMovementService.RecordAsync"/>.
/// <para>Specification: CHG-FEAT-008 §2.4, SDD-PROD-001 §2.5.1, SDD-INV-002.</para>
/// </summary>
public sealed class ProductionOutputEventConsumer : IConsumer<ProductionOutputEvent>
{
    private readonly IStockMovementService _stockMovements;
    private readonly ILogger<ProductionOutputEventConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductionOutputEventConsumer(
        IStockMovementService stockMovements,
        ILogger<ProductionOutputEventConsumer> logger)
    {
        _stockMovements = stockMovements;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<ProductionOutputEvent> context)
    {
        ProductionOutputEvent evt = context.Message;

        using IDisposable? scope = _logger.BeginScope(BuildLogScope(evt));

        if (!ValidateEvent(evt))
            return;

        RecordStockMovementRequest request = BuildRequest(evt);

        Result<StockMovementDto> result = await _stockMovements
            .RecordAsync(request, userId: evt.ProducedByUserId, context.CancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            _logger.LogError(
                "Stock movement failed for ProductionOutputEvent: code={ErrorCode}, detail={ErrorMessage}, ProductionOrderNumber={ProductionOrderNumber}, ProductId={ProductId}",
                result.ErrorCode, result.ErrorMessage, evt.ProductionOrderNumber, evt.ProductId);
            throw new InvalidOperationException(
                $"ProductionOutputEvent consumer failed: {result.ErrorCode} - {result.ErrorMessage}");
        }

        _logger.LogInformation(
            "Production output recorded: StockMovementId={StockMovementId}, ProductionOrderNumber={ProductionOrderNumber}, ProductionOutputId={ProductionOutputId}, ProductId={ProductId}, Quantity={Quantity}, BatchId={BatchId}",
            result.Value!.Id, evt.ProductionOrderNumber, evt.ProductionOutputId, evt.ProductId, request.Quantity, evt.BatchId);
    }

    /// <summary>
    /// Builds the structured logging scope for this consumer invocation.
    /// </summary>
    private static Dictionary<string, object?> BuildLogScope(ProductionOutputEvent evt)
    {
        return new Dictionary<string, object?>
        {
            ["CorrelationId"] = evt.CorrelationId,
            ["ProductionOrderNumber"] = evt.ProductionOrderNumber,
            ["ProductionOutputId"] = evt.ProductionOutputId,
            ["ProductId"] = evt.ProductId
        };
    }

    /// <summary>
    /// Validates the bare-minimum event field set. Returns false (and logs) when the event
    /// is malformed; malformed events are NOT thrown — retrying does not benefit a structurally
    /// broken event and would only delay DLQ.
    /// </summary>
    private bool ValidateEvent(ProductionOutputEvent evt)
    {
        if (evt.ProductionOrderId <= 0
            || evt.ProductionOutputId <= 0
            || evt.ProductId <= 0
            || evt.WarehouseId <= 0
            || evt.Quantity <= 0
            || evt.ProducedByUserId <= 0)
        {
            _logger.LogError(
                "ProductionOutputEvent failed structural validation and will be acknowledged without action: ProductionOrderId={ProductionOrderId}, ProductionOutputId={ProductionOutputId}, ProductId={ProductId}, WarehouseId={WarehouseId}, Quantity={Quantity}, ProducedByUserId={ProducedByUserId}",
                evt.ProductionOrderId, evt.ProductionOutputId, evt.ProductId, evt.WarehouseId, evt.Quantity, evt.ProducedByUserId);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Builds the <see cref="RecordStockMovementRequest"/> with positive quantity and the
    /// SourceEventId required for consumer-side idempotency. See CHG-FEAT-008 §2.4 B10.
    /// </summary>
    private static RecordStockMovementRequest BuildRequest(ProductionOutputEvent evt)
    {
        return new RecordStockMovementRequest
        {
            ProductId = evt.ProductId,
            WarehouseId = evt.WarehouseId,
            LocationId = evt.LocationId,
            Quantity = evt.Quantity,
            ReasonCode = StockMovementReason.ProductionOutput,
            BatchId = evt.BatchId,
            ReferenceNumber = evt.ProductionOrderNumber,
            SourceEventId = $"ProductionOutput:{evt.ProductionOutputId}",
            Notes = null
        };
    }
}
