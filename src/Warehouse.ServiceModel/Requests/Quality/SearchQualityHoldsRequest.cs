namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for searching quality holds with filters and pagination.
/// </summary>
public sealed record SearchQualityHoldsRequest
{
    /// <summary>Gets the status filter (Active, Released).</summary>
    public string? Status { get; init; }

    /// <summary>Gets the product ID filter.</summary>
    public int? ProductId { get; init; }

    /// <summary>Gets the batch ID filter.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the warehouse ID filter.</summary>
    public int? WarehouseId { get; init; }

    /// <summary>Gets the storage location ID filter.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the inspection-order back-reference filter.</summary>
    public int? InspectionOrderId { get; init; }

    /// <summary>Gets the placed-by user filter.</summary>
    public int? PlacedByUserId { get; init; }

    /// <summary>Gets the placed-date range start.</summary>
    public DateTime? PlacedFrom { get; init; }

    /// <summary>Gets the placed-date range end.</summary>
    public DateTime? PlacedTo { get; init; }

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
