namespace Warehouse.ServiceModel.DTOs.Production;

/// <summary>
/// Represents an immutable production operations event record.
/// </summary>
public sealed record ProductionEventDto
{
    /// <summary>Gets the event ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the event type.</summary>
    public required string EventType { get; init; }

    /// <summary>Gets the entity type (e.g., ProductionOrder, MaterialConsumption).</summary>
    public required string EntityType { get; init; }

    /// <summary>Gets the entity ID.</summary>
    public required int EntityId { get; init; }

    /// <summary>Gets the user ID.</summary>
    public required int UserId { get; init; }

    /// <summary>Gets the UTC timestamp when the event occurred.</summary>
    public required DateTime OccurredAtUtc { get; init; }

    /// <summary>Gets the denormalized MO number for display.</summary>
    public string? MoNumber { get; init; }

    /// <summary>Gets the denormalized work-center name for display.</summary>
    public string? WorkCenterName { get; init; }

    /// <summary>Gets the correlation ID from the originating request.</summary>
    public string? CorrelationId { get; init; }

    /// <summary>Gets the optional JSON payload.</summary>
    public string? Payload { get; init; }
}
