namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for searching production orders with filters and pagination.
/// </summary>
public sealed record SearchProductionOrdersRequest
{
    /// <summary>Gets the status filter.</summary>
    public string? Status { get; init; }

    /// <summary>Gets the MO number filter (starts-with).</summary>
    public string? MoNumber { get; init; }

    /// <summary>Gets the parent product ID filter.</summary>
    public int? ParentProductId { get; init; }

    /// <summary>Gets the work-center ID filter.</summary>
    public int? WorkCenterId { get; init; }

    /// <summary>Gets the destination warehouse ID filter.</summary>
    public int? DestinationWarehouseId { get; init; }

    /// <summary>Gets the created-date range start.</summary>
    public DateTime? DateFrom { get; init; }

    /// <summary>Gets the created-date range end.</summary>
    public DateTime? DateTo { get; init; }

    /// <summary>Gets the field to sort by. Supported: moNumber, createdAtUtc, plannedStartDate, status.</summary>
    public string? SortBy { get; init; }

    /// <summary>Gets whether to sort in descending order. Defaults to true (newest first).</summary>
    public bool SortDescending { get; init; } = true;

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
