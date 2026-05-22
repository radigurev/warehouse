namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for searching work centers with filters and pagination.
/// </summary>
public sealed record SearchWorkCentersRequest
{
    /// <summary>Gets the name filter (contains).</summary>
    public string? Name { get; init; }

    /// <summary>Gets the code filter (starts-with).</summary>
    public string? Code { get; init; }

    /// <summary>Gets the warehouse ID filter.</summary>
    public int? WarehouseId { get; init; }

    /// <summary>Gets the active-status filter.</summary>
    public bool? IsActive { get; init; }

    /// <summary>Gets the field to sort by. Supported: name, code, createdAtUtc.</summary>
    public string? SortBy { get; init; }

    /// <summary>Gets whether to sort in descending order. Defaults to false (alphabetical).</summary>
    public bool SortDescending { get; init; } = false;

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
