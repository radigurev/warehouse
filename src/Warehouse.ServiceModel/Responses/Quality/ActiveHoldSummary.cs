namespace Warehouse.ServiceModel.Responses.Quality;

/// <summary>
/// Compact projection of a single active quality hold returned by the active-check endpoint
/// (<c>GET /api/v1/quality-holds/active-check</c>). Mirrors the minimum set of fields the
/// Fulfillment consumer needs to surface operator-facing context. Per CHG-FEAT-009 §7.1.
/// </summary>
public sealed record ActiveHoldSummary
{
    /// <summary>Gets the hold identifier (primary key of the underlying <c>QualityHold</c> row).</summary>
    public required int HoldId { get; init; }

    /// <summary>Gets the optional batch identifier; null when the hold is not batch-scoped.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the optional storage location identifier; null when the hold is warehouse-wide.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the operator-supplied reason text describing why the hold was placed.</summary>
    public required string ReasonCode { get; init; }

    /// <summary>Gets the UTC timestamp when the hold was placed.</summary>
    public required DateTime PlacedAtUtc { get; init; }
}
