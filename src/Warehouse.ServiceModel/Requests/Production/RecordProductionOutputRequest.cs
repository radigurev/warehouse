namespace Warehouse.ServiceModel.Requests.Production;

/// <summary>
/// Request payload for recording finished-goods output against a production order.
/// </summary>
public sealed record RecordProductionOutputRequest
{
    /// <summary>Gets the target production-order line ID (must be the Output line on the parent order).</summary>
    public required int ProductionOrderLineId { get; init; }

    /// <summary>Gets the produced product ID (must match the line's product ID).</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the destination warehouse ID (defaults to MO's destination warehouse when null).</summary>
    public int? WarehouseId { get; init; }

    /// <summary>Gets the optional location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the produced quantity (must be greater than 0).</summary>
    public required decimal Quantity { get; init; }

    /// <summary>Gets the optional batch ID (required when the product has batch tracking enabled).</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the optional notes (max 500 characters).</summary>
    public string? Notes { get; init; }
}
