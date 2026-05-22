using Warehouse.Common.Interfaces;

namespace Warehouse.Production.DBModel.Models;

/// <summary>
/// Represents a production work center that owns one or more production orders.
/// <para>Conforms to ISA-95 Part 2 §5 Equipment Model — level "Work Center" (between Area and Work Unit).</para>
/// </summary>
public sealed class WorkCenter : IEntity
{
    /// <summary>
    /// Gets or sets the auto-incrementing primary key.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the unique work-center code.
    /// </summary>
    public required string Code { get; set; }

    /// <summary>
    /// Gets or sets the human-readable work-center name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// Gets or sets the warehouse ID this work center belongs to (cross-schema ref to inventory.Warehouses).
    /// </summary>
    public int WarehouseId { get; set; }

    /// <summary>
    /// Gets or sets the optional description.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Gets or sets the optional capacity-per-hour (units produced per hour).
    /// </summary>
    public decimal? CapacityPerHour { get; set; }

    /// <summary>
    /// Gets or sets the optional notes.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Gets or sets whether this work center is active (soft delete flag).
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Gets or sets the UTC creation timestamp.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who created this work center.
    /// </summary>
    public int CreatedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the UTC last-modification timestamp.
    /// </summary>
    public DateTime? ModifiedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who last modified this work center.
    /// </summary>
    public int? ModifiedByUserId { get; set; }

    /// <summary>
    /// Gets or sets the navigation collection of production orders associated with this work center.
    /// </summary>
    public ICollection<ProductionOrder> ProductionOrders { get; set; } = [];
}
