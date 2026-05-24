namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for searching quality test definitions with filters and pagination.
/// </summary>
public sealed record SearchQualityTestsRequest
{
    /// <summary>Gets the code filter (starts-with).</summary>
    public string? Code { get; init; }

    /// <summary>Gets the name filter (contains).</summary>
    public string? Name { get; init; }

    /// <summary>Gets the measurement kind filter.</summary>
    public string? MeasurementKind { get; init; }

    /// <summary>Gets the status filter.</summary>
    public string? Status { get; init; }

    /// <summary>Gets whether to return only Active tests.</summary>
    public bool? ActiveOnly { get; init; }

    /// <summary>Gets the field to sort by. Supported: code (default), name, version, createdAtUtc.</summary>
    public string? SortBy { get; init; }

    /// <summary>Gets whether to sort in descending order.</summary>
    public bool SortDescending { get; init; }

    /// <summary>Gets the page number (1-based).</summary>
    public int Page { get; init; } = 1;

    /// <summary>Gets the page size.</summary>
    public int PageSize { get; init; } = 25;
}
