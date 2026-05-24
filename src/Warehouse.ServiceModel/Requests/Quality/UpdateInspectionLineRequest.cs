namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for updating an existing inspection line (Draft only).
/// </summary>
public sealed record UpdateInspectionLineRequest
{
    /// <summary>Gets the updated sampled quantity.</summary>
    public required decimal SampledQuantity { get; init; }

    /// <summary>Gets the optional updated line notes.</summary>
    public string? Notes { get; init; }
}
