namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// DTO representation of a quality audit event row.
/// </summary>
public sealed record QualityEventDto
{
    /// <summary>Gets the event ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the event type.</summary>
    public required string EventType { get; init; }

    /// <summary>Gets the entity type.</summary>
    public required string EntityType { get; init; }

    /// <summary>Gets the affected entity ID.</summary>
    public required int EntityId { get; init; }

    /// <summary>Gets the user ID.</summary>
    public required int UserId { get; init; }

    /// <summary>Gets the UTC timestamp when the event occurred.</summary>
    public required DateTime OccurredAtUtc { get; init; }

    /// <summary>Gets the optional denormalized inspection-order number.</summary>
    public string? InspectionOrderNumber { get; init; }

    /// <summary>Gets the optional denormalized quality-test code.</summary>
    public string? QualityTestCode { get; init; }

    /// <summary>Gets the optional correlation ID.</summary>
    public string? CorrelationId { get; init; }

    /// <summary>Gets the optional JSON payload.</summary>
    public string? Payload { get; init; }
}
