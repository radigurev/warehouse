using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Warehouse.Common.Enums;
using Warehouse.Common.Models;
using Warehouse.Inventory.API.Interfaces.Stock;
using Warehouse.Inventory.DBModel;
using Warehouse.Inventory.DBModel.Models;
using Warehouse.ServiceModel.DTOs.Inventory;
using Warehouse.ServiceModel.Events;
using Warehouse.ServiceModel.Requests.Inventory;

namespace Warehouse.Inventory.API.Consumers;

/// <summary>
/// Consumes <see cref="MaterialConsumedEvent"/> published by Production.API and records
/// a negative <c>StockMovement</c> via <see cref="IStockMovementService.RecordAsync"/>.
/// After a successful record, performs a post-record <c>StockLevel</c> lookup and emits
/// a structured <see cref="LogLevel.Warning"/> entry when <c>QuantityOnHand &lt; 0</c>.
/// <para>Specification: CHG-FEAT-008 §2.3, §2.6 B22, §4 E6; CHG-ENH-008 §2.2 B6-B10;
/// SDD-PROD-001 §2.4.1, SDD-INV-002 §2.5.</para>
/// </summary>
public sealed class MaterialConsumedEventConsumer : IConsumer<MaterialConsumedEvent>
{
    private readonly IStockMovementService _stockMovements;
    private readonly InventoryDbContext _db;
    private readonly ILogger<MaterialConsumedEventConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public MaterialConsumedEventConsumer(
        IStockMovementService stockMovements,
        InventoryDbContext db,
        ILogger<MaterialConsumedEventConsumer> logger)
    {
        _stockMovements = stockMovements;
        _db = db;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<MaterialConsumedEvent> context)
    {
        MaterialConsumedEvent evt = context.Message;

        using IDisposable? scope = _logger.BeginScope(BuildLogScope(evt));

        if (!ValidateEvent(evt))
            return;

        RecordStockMovementRequest request = BuildRequest(evt);

        Result<StockMovementDto> result = await _stockMovements
            .RecordAsync(request, userId: evt.ConsumedByUserId, context.CancellationToken, allowNegativeStock: true)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            _logger.LogError(
                "Stock movement failed for MaterialConsumedEvent: code={ErrorCode}, detail={ErrorMessage}, ProductionOrderNumber={ProductionOrderNumber}, ProductId={ProductId}",
                result.ErrorCode, result.ErrorMessage, evt.ProductionOrderNumber, evt.ProductId);
            throw new InvalidOperationException(
                $"MaterialConsumedEvent consumer failed: {result.ErrorCode} - {result.ErrorMessage}");
        }

        _logger.LogInformation(
            "Production consumption recorded: StockMovementId={StockMovementId}, ProductionOrderNumber={ProductionOrderNumber}, MaterialConsumptionId={MaterialConsumptionId}, ProductId={ProductId}, Quantity={Quantity}",
            result.Value!.Id, evt.ProductionOrderNumber, evt.MaterialConsumptionId, evt.ProductId, request.Quantity);

        await InspectStockLevelForNegativeOnHandAsync(evt, context.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Builds the structured logging scope for this consumer invocation.
    /// </summary>
    private static Dictionary<string, object?> BuildLogScope(MaterialConsumedEvent evt)
    {
        return new Dictionary<string, object?>
        {
            ["CorrelationId"] = evt.CorrelationId,
            ["ProductionOrderNumber"] = evt.ProductionOrderNumber,
            ["MaterialConsumptionId"] = evt.MaterialConsumptionId,
            ["ProductId"] = evt.ProductId
        };
    }

    /// <summary>
    /// Validates the bare-minimum event field set. Returns false (and logs) when the event
    /// is malformed; malformed events are NOT thrown — retrying does not benefit a structurally
    /// broken event and would only delay DLQ.
    /// </summary>
    private bool ValidateEvent(MaterialConsumedEvent evt)
    {
        if (evt.ProductionOrderId <= 0
            || evt.MaterialConsumptionId <= 0
            || evt.ProductId <= 0
            || evt.WarehouseId <= 0
            || evt.Quantity <= 0
            || evt.ConsumedByUserId <= 0)
        {
            _logger.LogError(
                "MaterialConsumedEvent failed structural validation and will be acknowledged without action: ProductionOrderId={ProductionOrderId}, MaterialConsumptionId={MaterialConsumptionId}, ProductId={ProductId}, WarehouseId={WarehouseId}, Quantity={Quantity}, ConsumedByUserId={ConsumedByUserId}",
                evt.ProductionOrderId, evt.MaterialConsumptionId, evt.ProductId, evt.WarehouseId, evt.Quantity, evt.ConsumedByUserId);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Builds the <see cref="RecordStockMovementRequest"/> with sign-flipped quantity and
    /// the SourceEventId required for consumer-side idempotency. See CHG-FEAT-008 §2.3 B7.
    /// </summary>
    private static RecordStockMovementRequest BuildRequest(MaterialConsumedEvent evt)
    {
        return new RecordStockMovementRequest
        {
            ProductId = evt.ProductId,
            WarehouseId = evt.WarehouseId,
            LocationId = evt.LocationId,
            Quantity = -evt.Quantity,
            ReasonCode = StockMovementReason.ProductionConsumption,
            BatchId = evt.BatchId,
            ReferenceNumber = evt.ProductionOrderNumber,
            SourceEventId = $"MaterialConsumption:{evt.MaterialConsumptionId}",
            Notes = null
        };
    }

    /// <summary>
    /// Queries the resulting <see cref="StockLevel"/> row for the consumed tuple and emits
    /// a structured <see cref="LogLevel.Warning"/> entry when <c>QuantityOnHand &lt; 0</c>.
    /// <para>
    /// Per CHG-ENH-008 §2.3 B14-B15 / §4 E3-E4, a missing row or a query failure is logged
    /// at <see cref="LogLevel.Error"/> and swallowed — the movement is already persisted,
    /// so retrying the consume would not help. <see cref="OperationCanceledException"/>
    /// is allowed to propagate per B16.
    /// </para>
    /// </summary>
    private async Task InspectStockLevelForNegativeOnHandAsync(
        MaterialConsumedEvent evt,
        CancellationToken cancellationToken)
    {
        try
        {
            StockLevel? row = await _db.StockLevels
                .AsNoTracking()
                .FirstOrDefaultAsync(s =>
                    s.ProductId == evt.ProductId &&
                    s.WarehouseId == evt.WarehouseId &&
                    s.LocationId == evt.LocationId &&
                    s.BatchId == evt.BatchId,
                    cancellationToken)
                .ConfigureAwait(false);

            if (row is null)
            {
                _logger.LogError(
                    "StockLevel row missing after successful RecordAsync — skipping negative on-hand check: MaterialConsumptionId={MaterialConsumptionId}, ProductId={ProductId}, WarehouseId={WarehouseId}, LocationId={LocationId}, BatchId={BatchId}",
                    evt.MaterialConsumptionId, evt.ProductId, evt.WarehouseId, evt.LocationId, evt.BatchId);
                return;
            }

            if (row.QuantityOnHand < 0)
            {
                _logger.LogWarning(
                    "Negative on-hand detected after MaterialConsumedEvent {EventId}: Product={ProductId}, Warehouse={WarehouseId}, Location={LocationId}, Batch={BatchId}, QuantityOnHand={QuantityOnHand}, ProductionOrderNumber={ProductionOrderNumber}, CorrelationId={CorrelationId}",
                    evt.MaterialConsumptionId,
                    evt.ProductId,
                    evt.WarehouseId,
                    evt.LocationId,
                    evt.BatchId,
                    row.QuantityOnHand,
                    evt.ProductionOrderNumber,
                    evt.CorrelationId);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Post-record StockLevel lookup failed for MaterialConsumedEvent {EventId} — negative on-hand warning suppressed: ProductId={ProductId}, WarehouseId={WarehouseId}, LocationId={LocationId}, BatchId={BatchId}",
                evt.MaterialConsumptionId, evt.ProductId, evt.WarehouseId, evt.LocationId, evt.BatchId);
        }
    }
}
