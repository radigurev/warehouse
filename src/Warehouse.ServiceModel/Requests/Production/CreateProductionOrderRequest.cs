namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for creating a new production (manufacturing) order.
/// </summary>
public sealed record CreateProductionOrderRequest
{
    /// <summary>Gets the parent product ID (finished good to be produced).</summary>
    public required int ParentProductId { get; init; }

    /// <summary>Gets the BOM ID this order is derived from.</summary>
    public required int BomId { get; init; }

    /// <summary>Gets the planned output quantity (must be greater than 0).</summary>
    public required decimal PlannedOutputQuantity { get; init; }

    /// <summary>Gets the work-center ID.</summary>
    public required int WorkCenterId { get; init; }

    /// <summary>Gets the destination warehouse ID.</summary>
    public required int DestinationWarehouseId { get; init; }

    /// <summary>Gets the optional planned start date.</summary>
    public DateOnly? PlannedStartDate { get; init; }

    /// <summary>Gets the optional planned end date.</summary>
    public DateOnly? PlannedEndDate { get; init; }

    /// <summary>Gets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; init; }
}
