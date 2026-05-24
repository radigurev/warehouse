using Warehouse.Common.Interfaces;

namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Represents a quality hold blocking a (ProductId, BatchId, WarehouseId, LocationId?) tuple
/// from picking/shipping. Participates in ISA-95 Part 2 §7 Material Status Management.
/// </summary>
public sealed class QualityHold : IEntity
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the product ID (cross-schema ref to inventory.Products).</summary>
    public int ProductId { get; set; }

    /// <summary>Gets or sets the batch ID (cross-schema ref to inventory.Batches).</summary>
    public int BatchId { get; set; }

    /// <summary>Gets or sets the warehouse ID (cross-schema ref to inventory.Warehouses).</summary>
    public int WarehouseId { get; set; }

    /// <summary>Gets or sets the optional storage location ID; null indicates "warehouse-wide".</summary>
    public int? LocationId { get; set; }

    /// <summary>Gets or sets the reason text (1–200 characters).</summary>
    public required string Reason { get; set; }

    /// <summary>Gets or sets the optional inspection-order back-reference.</summary>
    public int? InspectionOrderId { get; set; }

    /// <summary>Gets or sets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; set; }

    /// <summary>Gets or sets the current status (Active, Released).</summary>
    public required string Status { get; set; }

    /// <summary>Gets or sets the UTC timestamp when the hold was placed.</summary>
    public DateTime PlacedAtUtc { get; set; }

    /// <summary>Gets or sets the user who placed the hold.</summary>
    public int PlacedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC release timestamp.</summary>
    public DateTime? ReleasedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who released the hold.</summary>
    public int? ReleasedByUserId { get; set; }

    /// <summary>Gets or sets the optional release reason text (max 500 characters).</summary>
    public string? ReleaseReason { get; set; }
}
