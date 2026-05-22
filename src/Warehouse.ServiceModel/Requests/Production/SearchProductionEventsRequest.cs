namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for searching production events with filters and pagination.
/// </summary>
public sealed record SearchProductionEventsRequest
{
    /// <summary>Gets the event-type filter.</summary>
    public string? EventType { get; init; }

    /// <summary>Gets the entity-type filter.</summary>
    public string? EntityType { get; init; }

    /// <summary>Gets the entity-ID filter.</summary>
    public int? EntityId { get; init; }

    /// <summary>Gets the user-ID filter.</summary>
    public int? UserId { get; init; }

    /// <summary>Gets the MO-number filter.</summary>
    public string? MoNumber { get; init; }

    /// <summary>Gets the date range start (OccurredAtUtc).</summary>
    public DateTime? DateFrom { get; init; }

    /// <summary>Gets the date range end (OccurredAtUtc).</summary>
    public DateTime? DateTo { get; init; }

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
