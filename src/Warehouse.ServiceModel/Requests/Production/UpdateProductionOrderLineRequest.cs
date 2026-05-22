namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for updating a production order line (Draft status only).
/// </summary>
public sealed record UpdateProductionOrderLineRequest
{
    /// <summary>Gets the new planned quantity (must be greater than 0).</summary>
    public required decimal PlannedQuantity { get; init; }

    /// <summary>Gets the optional notes (max 500 characters).</summary>
    public string? Notes { get; init; }
}
