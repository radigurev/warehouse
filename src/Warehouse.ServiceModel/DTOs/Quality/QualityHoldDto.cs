namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// DTO representation of a quality hold.
/// </summary>
public sealed record QualityHoldDto
{
    /// <summary>Gets the hold ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the batch ID.</summary>
    public required int BatchId { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional storage location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the reason text.</summary>
    public required string Reason { get; init; }

    /// <summary>Gets the optional inspection-order back-reference.</summary>
    public int? InspectionOrderId { get; init; }

    /// <summary>Gets the optional notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the current status (Active, Released).</summary>
    public required string Status { get; init; }

    /// <summary>Gets the UTC timestamp when the hold was placed.</summary>
    public required DateTime PlacedAtUtc { get; init; }

    /// <summary>Gets the user who placed the hold.</summary>
    public required int PlacedByUserId { get; init; }

    /// <summary>Gets the optional UTC release timestamp.</summary>
    public DateTime? ReleasedAtUtc { get; init; }

    /// <summary>Gets the optional user who released the hold.</summary>
    public int? ReleasedByUserId { get; init; }

    /// <summary>Gets the optional release reason.</summary>
    public string? ReleaseReason { get; init; }

    /// <summary>
    /// Gets a flag indicating that v1 hold semantics are advisory-only — Inventory / Fulfillment
    /// consumer-side enforcement is not yet wired (see SDD-QUAL-001 §2.4.4).
    /// </summary>
    public bool AdvisoryOnly { get; init; } = true;
}
