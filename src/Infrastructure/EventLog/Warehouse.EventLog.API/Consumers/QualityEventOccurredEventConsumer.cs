using MassTransit;
using Microsoft.EntityFrameworkCore;
using Warehouse.EventLog.DBModel;
using Warehouse.EventLog.DBModel.Models;
using Warehouse.ServiceModel.Events;

namespace Warehouse.EventLog.API.Consumers;

/// <summary>
/// Consumes Quality domain operations events and persists them as <see cref="QualityEvent"/> records.
/// Mirrors <c>ProductionEventOccurredEventConsumer</c>.
/// </summary>
public sealed class QualityEventOccurredEventConsumer : IConsumer<QualityEventOccurredEvent>
{
    private readonly EventLogDbContext _context;
    private readonly ILogger<QualityEventOccurredEventConsumer> _logger;

    /// <summary>
    /// Initializes a new instance with the specified dependencies.
    /// </summary>
    public QualityEventOccurredEventConsumer(EventLogDbContext context, ILogger<QualityEventOccurredEventConsumer> logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task Consume(ConsumeContext<QualityEventOccurredEvent> context)
    {
        QualityEventOccurredEvent message = context.Message;

        try
        {
            bool isDuplicate = await _context.QualityEvents.AnyAsync(e =>
                e.Domain == "Quality" &&
                e.EventType == message.EventType &&
                e.EntityType == message.EntityType &&
                e.EntityId == message.EntityId &&
                e.OccurredAtUtc == message.OccurredAtUtc).ConfigureAwait(false);

            if (isDuplicate)
            {
                _logger.LogDebug("Duplicate QualityEventOccurredEvent skipped: {EventType} {EntityType}:{EntityId} at {OccurredAtUtc}",
                    message.EventType, message.EntityType, message.EntityId, message.OccurredAtUtc);
                return;
            }

            QualityEvent qualityEvent = new()
            {
                Domain = "Quality",
                EventType = message.EventType,
                EntityType = message.EntityType,
                EntityId = message.EntityId,
                UserId = message.UserId,
                OccurredAtUtc = message.OccurredAtUtc,
                ReceivedAtUtc = DateTime.UtcNow,
                Payload = message.Payload,
                CorrelationId = message.CorrelationId,
                InspectionOrderNumber = message.InspectionOrderNumber,
                QualityTestCode = message.QualityTestCode
            };

            _context.QualityEvents.Add(qualityEvent);
            await _context.SaveChangesAsync().ConfigureAwait(false);

            _logger.LogInformation("Persisted QualityEvent: {EventType} {EntityType}:{EntityId}",
                message.EventType, message.EntityType, message.EntityId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist QualityEventOccurredEvent: {EventType} {EntityType}:{EntityId}. Payload: {Payload}",
                message.EventType, message.EntityType, message.EntityId, message.Payload);
        }
    }
}
