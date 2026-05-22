namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Production.API when a material consumption is successfully recorded.
/// Consumed by Inventory to create an immutable StockMovement with reason ProductionConsumption.
/// </summary>
public sealed record MaterialConsumedEvent : ICorrelatedEvent
{
    /// <summary>Gets the production order ID.</summary>
    public required int ProductionOrderId { get; init; }

    /// <summary>Gets the production order number.</summary>
    public required string ProductionOrderNumber { get; init; }

    /// <summary>Gets the material consumption record ID.</summary>
    public required int MaterialConsumptionId { get; init; }

    /// <summary>Gets the consumed product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the source warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional storage-location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the consumed quantity (positive — Inventory negates when writing the StockMovement).</summary>
    public required decimal Quantity { get; init; }

    /// <summary>Gets the optional batch ID.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the user who recorded the consumption.</summary>
    public required int ConsumedByUserId { get; init; }

    /// <summary>Gets the UTC consumption timestamp.</summary>
    public required DateTime ConsumedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
