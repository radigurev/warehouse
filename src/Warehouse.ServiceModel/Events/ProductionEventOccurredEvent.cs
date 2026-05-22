namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Production.API when a production operations event is recorded.
/// Consumed by EventLog for centralized operations event logging (mirrors PurchaseEventOccurredEvent).
/// </summary>
public sealed record ProductionEventOccurredEvent : ICorrelatedEvent
{
    /// <summary>Gets the event type (e.g., ProductionOrderCreated, MaterialConsumed).</summary>
    public required string EventType { get; init; }

    /// <summary>Gets the entity type (e.g., ProductionOrder, MaterialConsumption).</summary>
    public required string EntityType { get; init; }

    /// <summary>Gets the source entity primary key.</summary>
    public required int EntityId { get; init; }

    /// <summary>Gets the user who triggered the event.</summary>
    public required int UserId { get; init; }

    /// <summary>Gets the UTC timestamp when the event occurred.</summary>
    public required DateTime OccurredAtUtc { get; init; }

    /// <summary>Gets the JSON event payload.</summary>
    public string? Payload { get; init; }

    /// <summary>Gets the denormalized MO number for display.</summary>
    public string? MoNumber { get; init; }

    /// <summary>Gets the denormalized work-center name for display.</summary>
    public string? WorkCenterName { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
