namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Quality.API after every QualityEvent insert. Consumed by EventLog for centralized
/// operations event logging (mirrors <see cref="ProductionEventOccurredEvent"/> and
/// <see cref="PurchaseEventOccurredEvent"/>). Event naming: Quality.QualityEvent.Occurred.
/// See SDD-QUAL-001 §2.7.5.
/// </summary>
public sealed record QualityEventOccurredEvent : ICorrelatedEvent
{
    /// <summary>Gets the event type.</summary>
    public required string EventType { get; init; }

    /// <summary>Gets the entity type.</summary>
    public required string EntityType { get; init; }

    /// <summary>Gets the source entity primary key.</summary>
    public required int EntityId { get; init; }

    /// <summary>Gets the user who triggered the event.</summary>
    public required int UserId { get; init; }

    /// <summary>Gets the UTC timestamp when the event occurred.</summary>
    public required DateTime OccurredAtUtc { get; init; }

    /// <summary>Gets the optional JSON event payload.</summary>
    public string? Payload { get; init; }

    /// <summary>Gets the optional denormalized inspection-order number for display.</summary>
    public string? InspectionOrderNumber { get; init; }

    /// <summary>Gets the optional denormalized quality-test code for display.</summary>
    public string? QualityTestCode { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
