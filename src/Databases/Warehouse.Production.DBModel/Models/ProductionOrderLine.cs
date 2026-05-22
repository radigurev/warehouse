using Warehouse.Common.Interfaces;

namespace Warehouse.Production.DBModel.Models;

/// <summary>
/// Represents a single material line on a production order.
/// <para>Input lines describe raw materials to consume; the single Output line describes the finished good.</para>
/// </summary>
public sealed class ProductionOrderLine : IEntity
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
    /// Gets or sets the line kind. One of: Input, Output.
    /// </summary>
    public required string LineKind { get; set; }

    /// <summary>
    /// Gets or sets the product ID (cross-schema ref to inventory.Products).
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>
    /// Gets or sets the planned quantity (consumption planned for Input, production planned for Output).
    /// </summary>
    public decimal PlannedQuantity { get; set; }

    /// <summary>
    /// Gets or sets the cumulative recorded consumption quantity (Input lines only).
    /// </summary>
    public decimal ConsumedQuantity { get; set; }

    /// <summary>
    /// Gets or sets the cumulative recorded production quantity (Output line only).
    /// </summary>
    public decimal ProducedQuantity { get; set; }

    /// <summary>
    /// Gets or sets the optional notes (max 500 characters).
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Gets or sets the navigation property to the production order.
    /// </summary>
    public ProductionOrder ProductionOrder { get; set; } = null!;
}
