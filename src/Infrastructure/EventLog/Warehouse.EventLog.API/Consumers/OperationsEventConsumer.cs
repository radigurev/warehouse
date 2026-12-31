using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.EventLog.DBModel;
using Warehouse.EventLog.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.EventLog.API.Consumers;

/// <summary>
/// Consumes one domain event contract and persists it as the matching operations event record.
/// </summary>
public sealed class OperationsEventConsumer<TEvent> : IConsumer<TEvent>
    where TEvent : class
{
    private readonly EventLogDbContext _context;
    private readonly ILogger<OperationsEventConsumer<TEvent>> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public OperationsEventConsumer(EventLogDbContext context, ILogger<OperationsEventConsumer<TEvent>> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<TEvent> context)
    {
        OperationsEvent entity = ToEntity(context.Message);
        entity.ReceivedAtUtc = DateTime.UtcNow;

        try
        {
            bool isDuplicate = await _context.OperationsEvents.AnyAsync(e =>
                e.Domain == entity.Domain &&
                e.EventType == entity.EventType &&
                e.EntityType == entity.EntityType &&
                e.EntityId == entity.EntityId &&
                e.OccurredAtUtc == entity.OccurredAtUtc).ConfigureAwait(false);

            if (isDuplicate)
            {
                _logger.LogDebug("Duplicate {EventName} skipped: {EventType} {EntityType}:{EntityId} at {OccurredAtUtc}",
                    typeof(TEvent).Name, entity.EventType, entity.EntityType, entity.EntityId, entity.OccurredAtUtc);
                return;
            }

            _context.OperationsEvents.Add(entity);
            await _context.SaveChangesAsync().ConfigureAwait(false);

            _logger.LogInformation("Persisted {EventName}: {EventType} {EntityType}:{EntityId}",
                typeof(TEvent).Name, entity.EventType, entity.EntityType, entity.EntityId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist {EventName}: {EventType} {EntityType}:{EntityId}. Payload: {Payload}",
                typeof(TEvent).Name, entity.EventType, entity.EntityType, entity.EntityId, entity.Payload);
        }
    }

    /// <summary>
    /// Maps an event message to the entity of its domain.
    /// </summary>
    private static OperationsEvent ToEntity(TEvent message) => message switch
    {
        AuthAuditLoggedEvent e => new AuthEvent
        {
            Domain = "Auth", Action = e.Action, Resource = e.Resource, IpAddress = e.IpAddress, Username = e.Username,
            EventType = e.Action, EntityType = e.Resource ?? "Unknown", EntityId = 0, UserId = e.UserId ?? 0,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Details, CorrelationId = e.CorrelationId
        },
        CustomerEventOccurredEvent e => new CustomerEvent
        {
            Domain = "Customers", CustomerName = e.CustomerName, CustomerCode = e.CustomerCode,
            EventType = e.EventType, EntityType = e.EntityType, EntityId = e.EntityId, UserId = e.UserId,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Payload, CorrelationId = e.CorrelationId
        },
        FulfillmentEventOccurredEvent e => new FulfillmentEvent
        {
            Domain = "Fulfillment", CustomerName = e.CustomerName, DocumentNumber = e.DocumentNumber,
            EventType = e.EventType, EntityType = e.EntityType, EntityId = e.EntityId, UserId = e.UserId,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Payload, CorrelationId = e.CorrelationId
        },
        InventoryEventOccurredEvent e => new InventoryEvent
        {
            Domain = "Inventory", WarehouseName = e.WarehouseName, ProductInfo = e.ProductInfo,
            EventType = e.EventType, EntityType = e.EntityType, EntityId = e.EntityId, UserId = e.UserId,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Payload, CorrelationId = e.CorrelationId
        },
        ProductionEventOccurredEvent e => new ProductionEvent
        {
            Domain = "Production", MoNumber = e.MoNumber, WorkCenterName = e.WorkCenterName,
            EventType = e.EventType, EntityType = e.EntityType, EntityId = e.EntityId, UserId = e.UserId,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Payload, CorrelationId = e.CorrelationId
        },
        PurchaseEventOccurredEvent e => new PurchaseEvent
        {
            Domain = "Purchasing", SupplierName = e.SupplierName, DocumentNumber = e.DocumentNumber,
            EventType = e.EventType, EntityType = e.EntityType, EntityId = e.EntityId, UserId = e.UserId,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Payload, CorrelationId = e.CorrelationId
        },
        QualityEventOccurredEvent e => new QualityEvent
        {
            Domain = "Quality", InspectionOrderNumber = e.InspectionOrderNumber, QualityTestCode = e.QualityTestCode,
            EventType = e.EventType, EntityType = e.EntityType, EntityId = e.EntityId, UserId = e.UserId,
            OccurredAtUtc = e.OccurredAtUtc, Payload = e.Payload, CorrelationId = e.CorrelationId
        },
        _ => throw new InvalidOperationException($"Event type '{typeof(TEvent).Name}' has no operations event mapping.")
    };
}
