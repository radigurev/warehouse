namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for releasing an active quality hold.
/// </summary>
public sealed record ReleaseQualityHoldRequest
{
    /// <summary>Gets the optional release reason text (max 500 characters).</summary>
    public string? ReleaseReason { get; init; }
}
