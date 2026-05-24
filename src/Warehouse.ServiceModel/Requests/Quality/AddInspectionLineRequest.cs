namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for adding an inspection line to a Draft inspection order.
/// </summary>
public sealed record AddInspectionLineRequest
{
    /// <summary>Gets the quality test ID (must reference an Active QualityTest).</summary>
    public required int QualityTestId { get; init; }

    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the optional batch ID (required for batch-tracked products).</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the optional storage location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the sampled quantity (must be 0 or greater).</summary>
    public required decimal SampledQuantity { get; init; }

    /// <summary>Gets the optional line notes (max 500 characters).</summary>
    public string? Notes { get; init; }
}
