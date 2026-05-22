namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Production.API when a finished-goods output is successfully recorded.
/// Consumed by Inventory to create an immutable StockMovement with reason ProductionOutput.
/// </summary>
public sealed record ProductionOutputEvent : ICorrelatedEvent
{
    /// <summary>Gets the production order ID.</summary>
    public required int ProductionOrderId { get; init; }

    /// <summary>Gets the production order number.</summary>
    public required string ProductionOrderNumber { get; init; }

    /// <summary>Gets the production output record ID.</summary>
    public required int ProductionOutputId { get; init; }

    /// <summary>Gets the produced product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the destination warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional storage-location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the produced quantity.</summary>
    public required decimal Quantity { get; init; }

    /// <summary>Gets the optional batch ID.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the user who recorded the output.</summary>
    public required int ProducedByUserId { get; init; }

    /// <summary>Gets the UTC production timestamp.</summary>
    public required DateTime ProducedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
