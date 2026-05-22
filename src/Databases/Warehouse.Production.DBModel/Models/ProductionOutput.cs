using Warehouse.Common.Interfaces;

namespace Warehouse.Production.DBModel.Models;

/// <summary>
/// Represents an immutable record of finished-goods output produced against a production order.
/// <para>Conforms to ISA-95 Material Movement (Production Output).</para>
/// </summary>
public sealed class ProductionOutput : IEntity
{
    /// <summary>
    /// Gets or sets the auto-incrementing primary key.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key to the production order.
    /// </summary>
    public int ProductionOrderId { get; set; }

    /// <summary>
    /// Gets or sets the foreign key to the production order line (must be the Output line).
    /// </summary>
    public int ProductionOrderLineId { get; set; }

    /// <summary>
    /// Gets or sets the product ID produced (cross-schema ref to inventory.Products).
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>
    /// Gets or sets the warehouse ID where the output was received (cross-schema ref to inventory.Warehouses).
    /// </summary>
    public int WarehouseId { get; set; }

    /// <summary>
    /// Gets or sets the optional storage-location ID (cross-schema ref to inventory.StorageLocations).
    /// </summary>
    public int? LocationId { get; set; }

    /// <summary>
    /// Gets or sets the optional batch ID (required when the product has batch tracking enabled).
    /// </summary>
    public int? BatchId { get; set; }

    /// <summary>
    /// Gets or sets the produced quantity.
    /// </summary>
    public decimal Quantity { get; set; }

    /// <summary>
    /// Gets or sets the optional notes.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the output was recorded.
    /// </summary>
    public DateTime ProducedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who recorded the output.
    /// </summary>
    public int ProducedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the navigation property to the production order.
    /// </summary>
    public ProductionOrder ProductionOrder { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation property to the production order line.
    /// </summary>
    public ProductionOrderLine ProductionOrderLine { get; set; } = null!;
}
