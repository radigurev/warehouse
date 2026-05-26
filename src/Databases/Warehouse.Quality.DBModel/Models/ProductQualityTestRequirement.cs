namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Maps a <c>Product</c> (cross-context reference to <c>inventory.Products</c>) to a
/// <c>QualityTest</c> that MUST be executed when a goods-receipt or production-output
/// lifecycle event materialises an inspection order for that product. Rows are never
/// physically deleted; <c>IsActive = false</c> represents a soft-unlinked relationship.
/// <para>Specification: CHG-FEAT-010, SDD-QUAL-001 §2.2.4.</para>
/// </summary>
public sealed class ProductQualityTestRequirement
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the product identifier (cross-context reference to
    /// <c>inventory.Products</c>; no physical foreign key — validated at write time via
    /// <c>IInventoryClient.GetProductByIdAsync</c>).
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>Gets or sets the quality test identifier (FK to <c>quality.QualityTests</c>).</summary>
    public int QualityTestId { get; set; }

    /// <summary>
    /// Gets or sets the trigger scope at which the requirement applies (one of
    /// <c>GoodsReceipt</c>, <c>ProductionOutput</c>, <c>Both</c>). Stored as a string
    /// column with the enum name.
    /// </summary>
    public required string RequiredOn { get; set; }

    /// <summary>
    /// Gets or sets whether this requirement is currently active. Soft-deactivated rows
    /// (<c>false</c>) remain in the table to preserve an append-only audit trail and to
    /// permit re-activation via the link endpoint.
    /// </summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the most recent link action (insert or re-activation).</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Gets or sets the user who performed the most recent link action.</summary>
    public int CreatedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC timestamp of the most recent unlink (soft-delete) action.</summary>
    public DateTime? DeactivatedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who performed the most recent unlink action.</summary>
    public int? DeactivatedByUserId { get; set; }

    /// <summary>Gets or sets the navigation reference to the linked <see cref="QualityTest"/>.</summary>
    public QualityTest QualityTest { get; set; } = null!;
}
