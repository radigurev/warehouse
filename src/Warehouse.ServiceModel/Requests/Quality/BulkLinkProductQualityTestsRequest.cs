namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Admin bulk-link payload for materialising the Cartesian product of supplied
/// <c>ProductIds</c> and <c>QualityTestIds</c> as active product-test requirement rows.
/// Idempotent — pre-existing rows are skipped (not duplicated). Per CHG-FEAT-010
/// migration plan (operator-driven one-time backfill).
/// </summary>
public sealed record BulkLinkProductQualityTestsRequest
{
    /// <summary>Gets the product identifiers to include in the Cartesian product.</summary>
    public required IReadOnlyList<int> ProductIds { get; init; }

    /// <summary>Gets the quality test identifiers to include in the Cartesian product.</summary>
    public required IReadOnlyList<int> QualityTestIds { get; init; }

    /// <summary>
    /// Gets the trigger scope applied uniformly to every materialised row. Must be one
    /// of <c>GoodsReceipt</c>, <c>ProductionOutput</c>, or <c>Both</c>.
    /// </summary>
    public required string RequiredOn { get; init; }
}
