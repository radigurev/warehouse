namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// DTO representation of a <c>ProductQualityTestRequirement</c> — the per-product
/// mapping of a quality test that must be executed on consumer-driven inspection
/// orders. Per CHG-FEAT-010 §1 / §7.1.
/// </summary>
public sealed record ProductQualityTestRequirementDto
{
    /// <summary>Gets the requirement identifier.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the product identifier (cross-context reference to <c>inventory.Products</c>).</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the quality test identifier (FK to <c>quality.QualityTests</c>).</summary>
    public required int QualityTestId { get; init; }

    /// <summary>Gets the quality test code (snapshotted from the navigation property).</summary>
    public required string QualityTestCode { get; init; }

    /// <summary>Gets the quality test name (snapshotted from the navigation property).</summary>
    public required string QualityTestName { get; init; }

    /// <summary>
    /// Gets the requirement scope (one of <c>GoodsReceipt</c>, <c>ProductionOutput</c>,
    /// <c>Both</c>).
    /// </summary>
    public required string RequiredOn { get; init; }

    /// <summary>Gets whether this requirement is currently active (not soft-deleted).</summary>
    public required bool IsActive { get; init; }

    /// <summary>Gets the UTC timestamp of the most recent link action.</summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>Gets the optional UTC timestamp of the most recent unlink (soft-delete) action.</summary>
    public DateTime? DeactivatedAtUtc { get; init; }
}
