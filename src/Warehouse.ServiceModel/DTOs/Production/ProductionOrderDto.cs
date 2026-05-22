namespace Warehouse.ServiceModel.DTOs.Production;

/// <summary>
/// Lightweight production order representation for list views.
/// </summary>
public sealed record ProductionOrderDto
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
    /// Gets the UTC creation timestamp.
    /// </summary>
    public required DateTime CreatedAtUtc { get; init; }
}
