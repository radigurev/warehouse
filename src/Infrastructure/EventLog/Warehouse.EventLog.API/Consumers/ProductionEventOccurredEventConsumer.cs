using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.EventLog.DBModel;
using Warehouse.EventLog.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.EventLog.API.Consumers;

/// <summary>
/// Consumes Production domain operations events and persists them as ProductionEvent records.
/// </summary>
public sealed class ProductionEventOccurredEventConsumer : IConsumer<ProductionEventOccurredEvent>
{
    private readonly EventLogDbContext _context;
    private readonly ILogger<ProductionEventOccurredEventConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public ProductionEventOccurredEventConsumer(EventLogDbContext context, ILogger<ProductionEventOccurredEventConsumer> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<ProductionEventOccurredEvent> context)
    {
        ProductionEventOccurredEvent message = context.Message;

        try
        {
            bool isDuplicate = await _context.ProductionEvents.AnyAsync(e =>
                e.Domain == "Production" &&
                e.EventType == message.EventType &&
                e.EntityType == message.EntityType &&
                e.EntityId == message.EntityId &&
                e.OccurredAtUtc == message.OccurredAtUtc).ConfigureAwait(false);

            if (isDuplicate)
            {
                _logger.LogDebug("Duplicate ProductionEventOccurredEvent skipped: {EventType} {EntityType}:{EntityId} at {OccurredAtUtc}",
                    message.EventType, message.EntityType, message.EntityId, message.OccurredAtUtc);
                return;
            }

            ProductionEvent productionEvent = new()
            {
                Domain = "Production",
                EventType = message.EventType,
                EntityType = message.EntityType,
                EntityId = message.EntityId,
                UserId = message.UserId,
                OccurredAtUtc = message.OccurredAtUtc,
                ReceivedAtUtc = DateTime.UtcNow,
                Payload = message.Payload,
                CorrelationId = message.CorrelationId,
                MoNumber = message.MoNumber,
                WorkCenterName = message.WorkCenterName
            };

            _context.ProductionEvents.Add(productionEvent);
            await _context.SaveChangesAsync().ConfigureAwait(false);

            _logger.LogInformation("Persisted ProductionEvent: {EventType} {EntityType}:{EntityId}",
                message.EventType, message.EntityType, message.EntityId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist ProductionEventOccurredEvent: {EventType} {EntityType}:{EntityId}. Payload: {Payload}",
                message.EventType, message.EntityType, message.EntityId, message.Payload);
        }
    }
}
