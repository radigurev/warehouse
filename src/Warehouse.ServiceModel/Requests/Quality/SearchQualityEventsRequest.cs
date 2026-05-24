namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for searching quality audit events with filters and pagination.
/// </summary>
public sealed record SearchQualityEventsRequest
{
    /// <summary>Gets the event type filter.</summary>
    public string? EventType { get; init; }

    /// <summary>Gets the entity type filter.</summary>
    public string? EntityType { get; init; }

    /// <summary>Gets the entity ID filter.</summary>
    public int? EntityId { get; init; }

    /// <summary>Gets the user ID filter.</summary>
    public int? UserId { get; init; }

    /// <summary>Gets the inspection-order number filter.</summary>
    public string? InspectionOrderNumber { get; init; }

    /// <summary>Gets the quality-test code filter.</summary>
    public string? QualityTestCode { get; init; }

    /// <summary>Gets the occurred-date range start.</summary>
    public DateTime? DateFrom { get; init; }

    /// <summary>Gets the occurred-date range end.</summary>
    public DateTime? DateTo { get; init; }

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
