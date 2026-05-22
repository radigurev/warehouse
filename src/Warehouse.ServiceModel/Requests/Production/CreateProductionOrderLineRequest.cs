namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for adding an Input line to a Draft production order.
/// </summary>
public sealed record CreateProductionOrderLineRequest
{
    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the planned quantity (must be greater than 0).</summary>
    public required decimal PlannedQuantity { get; init; }

    /// <summary>Gets the optional notes (max 500 characters).</summary>
    public string? Notes { get; init; }
}
