namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for updating a production order header (Draft status only).
/// </summary>
public sealed record UpdateProductionOrderHeaderRequest
{
    /// <summary>Gets the new planned output quantity.</summary>
    public required decimal PlannedOutputQuantity { get; init; }

    /// <summary>Gets the new work-center ID.</summary>
    public required int WorkCenterId { get; init; }

    /// <summary>Gets the new destination warehouse ID.</summary>
    public required int DestinationWarehouseId { get; init; }

    /// <summary>Gets the optional planned start date.</summary>
    public DateOnly? PlannedStartDate { get; init; }

    /// <summary>Gets the optional planned end date.</summary>
    public DateOnly? PlannedEndDate { get; init; }

    /// <summary>Gets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; init; }
}
