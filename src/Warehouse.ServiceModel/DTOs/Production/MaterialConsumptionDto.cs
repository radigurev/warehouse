namespace Warehouse.ServiceModel.DTOs.Production;

/// <summary>
/// Represents an immutable material-consumption record against a production order.
/// </summary>
public sealed record MaterialConsumptionDto
{
    /// <summary>Gets the consumption record ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the parent production order ID.</summary>
    public required int ProductionOrderId { get; init; }

    /// <summary>Gets the production order line ID (an Input line).</summary>
    public required int ProductionOrderLineId { get; init; }

    /// <summary>Gets the consumed product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the source warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the optional batch ID.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the consumed quantity.</summary>
    public required decimal Quantity { get; init; }

    /// <summary>Gets the optional notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the UTC timestamp the consumption was recorded.</summary>
    public required DateTime ConsumedAtUtc { get; init; }

    /// <summary>Gets the ID of the user who recorded the consumption.</summary>
    public required int ConsumedByUserId { get; init; }
}
