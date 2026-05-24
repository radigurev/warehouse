namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for searching inspection orders with filters and pagination.
/// </summary>
public sealed record SearchInspectionOrdersRequest
{
    /// <summary>Gets the status filter.</summary>
    public string? Status { get; init; }

    /// <summary>Gets the trigger source filter.</summary>
    public string? TriggerSource { get; init; }

    /// <summary>Gets the source reference type filter.</summary>
    public string? SourceReferenceType { get; init; }

    /// <summary>Gets the source reference ID filter.</summary>
    public int? SourceReferenceId { get; init; }

    /// <summary>Gets the warehouse ID filter.</summary>
    public int? WarehouseId { get; init; }

    /// <summary>Gets the product ID filter (matches any line).</summary>
    public int? ProductId { get; init; }

    /// <summary>Gets the batch ID filter (matches any line).</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the aggregate result filter.</summary>
    public string? AggregateResult { get; init; }

    /// <summary>Gets the inspection order number filter (starts-with).</summary>
    public string? InspectionOrderNumber { get; init; }

    /// <summary>Gets the created-date range start.</summary>
    public DateTime? DateFrom { get; init; }

    /// <summary>Gets the created-date range end.</summary>
    public DateTime? DateTo { get; init; }

    /// <summary>Gets the field to sort by.</summary>
    public string? SortBy { get; init; }

    /// <summary>Gets whether to sort in descending order.</summary>
    public bool SortDescending { get; init; } = true;

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
