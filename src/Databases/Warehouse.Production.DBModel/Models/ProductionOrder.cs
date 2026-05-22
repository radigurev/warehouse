using Warehouse.Common.Interfaces;

namespace Warehouse.Production.DBModel.Models;

/// <summary>
/// Represents a manufacturing/production order (MO) with status lifecycle and material lines.
/// <para>Conforms to ISA-95 Operations Request (Production).</para>
/// </summary>
public sealed class ProductionOrder : IEntity
{
    /// <summary>
    /// Gets or sets the auto-incrementing primary key.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the unique MO number (format: MO-YYYYMMDD-NNNN).
    /// </summary>
    public required string MoNumber { get; set; }

    /// <summary>
    /// Gets or sets the current MO status.
    /// </summary>
    public required string Status { get; set; }

    /// <summary>
    /// Gets or sets the parent product ID (the finished good to be produced; cross-schema ref to inventory.Products).
    /// </summary>
    public int ParentProductId { get; set; }

    /// <summary>
    /// Gets or sets the BOM ID this order is derived from (cross-schema ref to inventory.BillOfMaterials).
    /// </summary>
    public int BomId { get; set; }

    /// <summary>
    /// Gets or sets the planned output quantity.
    /// </summary>
    public decimal PlannedOutputQuantity { get; set; }

    /// <summary>
    /// Gets or sets the foreign key to the work center.
    /// </summary>
    public int WorkCenterId { get; set; }

    /// <summary>
    /// Gets or sets the destination warehouse ID (where finished goods are received; cross-schema ref to inventory.Warehouses).
    /// </summary>
    public int DestinationWarehouseId { get; set; }

    /// <summary>
    /// Gets or sets the optional planned start date.
    /// </summary>
    public DateOnly? PlannedStartDate { get; set; }

    /// <summary>
    /// Gets or sets the optional planned end date.
    /// </summary>
    public DateOnly? PlannedEndDate { get; set; }

    /// <summary>
    /// Gets or sets the optional notes.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Gets or sets the UTC creation timestamp.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who created this MO.
    /// </summary>
    public int CreatedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC last-modification timestamp.
    /// </summary>
    public DateTime? ModifiedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who last modified this MO.
    /// </summary>
    public int? ModifiedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC release timestamp.
    /// </summary>
    public DateTime? ReleasedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who released this MO.
    /// </summary>
    public int? ReleasedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC start timestamp.
    /// </summary>
    public DateTime? StartedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who started this MO.
    /// </summary>
    public int? StartedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC completion timestamp.
    /// </summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who completed this MO.
    /// </summary>
    public int? CompletedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC close timestamp.
    /// </summary>
    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who closed this MO.
    /// </summary>
    public int? ClosedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC cancellation timestamp.
    /// </summary>
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who cancelled this MO.
    /// </summary>
    public int? CancelledByUserId { get; set; }

    /// <summary>
    /// Gets or sets the navigation property to the work center.
    /// </summary>
    public WorkCenter WorkCenter { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of production order lines.
    /// </summary>
    public ICollection<ProductionOrderLine> Lines { get; set; } = [];

    /// <summary>
    /// Gets or sets the navigation collection of material consumption records.
    /// </summary>
    public ICollection<MaterialConsumption> MaterialConsumptions { get; set; } = [];

    /// <summary>
    /// Gets or sets the navigation collection of production output records.
    /// </summary>
    public ICollection<ProductionOutput> ProductionOutputs { get; set; } = [];
}
