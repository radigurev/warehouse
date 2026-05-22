namespace Warehouse.ServiceModel.DTOs.Production;

/// <summary>
/// Full production order representation including lines and lifecycle timestamps.
/// </summary>
public sealed record ProductionOrderDetailDto
{
    /// <summary>
    /// Gets the production order ID.
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// Gets the unique MO number.
    /// </summary>
    public required string MoNumber { get; init; }

    /// <summary>
    /// Gets the current status.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Gets the parent product ID.
    /// </summary>
    public required int ParentProductId { get; init; }

    /// <summary>
    /// Gets the BOM ID this order is derived from.
    /// </summary>
    public required int BomId { get; init; }

    /// <summary>
    /// Gets the planned output quantity.
    /// </summary>
    public required decimal PlannedOutputQuantity { get; init; }

    /// <summary>
    /// Gets the work-center ID.
    /// </summary>
    public required int WorkCenterId { get; init; }

    /// <summary>
    /// Gets the work-center name.
    /// </summary>
    public required string WorkCenterName { get; init; }

    /// <summary>
    /// Gets the destination warehouse ID.
    /// </summary>
    public required int DestinationWarehouseId { get; init; }

    /// <summary>
    /// Gets the optional planned start date.
    /// </summary>
    public DateOnly? PlannedStartDate { get; init; }

    /// <summary>
    /// Gets the optional planned end date.
    /// </summary>
    public DateOnly? PlannedEndDate { get; init; }

    /// <summary>
    /// Gets the optional notes.
    /// </summary>
    public string? Notes { get; init; }

    /// <summary>
    /// Gets the UTC creation timestamp.
    /// </summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>
    /// Gets the UTC release timestamp.
    /// </summary>
    public DateTime? ReleasedAtUtc { get; init; }

    /// <summary>
    /// Gets the UTC start timestamp.
    /// </summary>
    public DateTime? StartedAtUtc { get; init; }

    /// <summary>
    /// Gets the UTC completion timestamp.
    /// </summary>
    public DateTime? CompletedAtUtc { get; init; }

    /// <summary>
    /// Gets the UTC close timestamp.
    /// </summary>
    public DateTime? ClosedAtUtc { get; init; }

    /// <summary>
    /// Gets the UTC cancellation timestamp.
    /// </summary>
    public DateTime? CancelledAtUtc { get; init; }

    /// <summary>
    /// Gets the collection of production order lines.
    /// </summary>
    public required IReadOnlyList<ProductionOrderLineDto> Lines { get; init; }
}
