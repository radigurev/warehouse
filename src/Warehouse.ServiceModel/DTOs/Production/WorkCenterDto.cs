namespace Warehouse.ServiceModel.DTOs.Production;

/// <summary>
/// Represents a work center master-data record.
/// </summary>
public sealed record WorkCenterDto
{
    /// <summary>
    /// Gets the work-center ID.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the unique work-center code.
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// Gets the work-center name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the warehouse ID this work center belongs to.
    /// </summary>
    public required int WarehouseId { get; init; }

    /// <summary>
    /// Gets the optional description.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets the optional capacity-per-hour.
    /// </summary>
    public decimal? CapacityPerHour { get; init; }

    /// <summary>
    /// Gets the optional notes.
    /// </summary>
    public string? Notes { get; init; }

    /// <summary>
    /// Gets whether this work center is active.
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// Gets the UTC creation timestamp.
    /// </summary>
    public required DateTime CreatedAtUtc { get; init; }
}
