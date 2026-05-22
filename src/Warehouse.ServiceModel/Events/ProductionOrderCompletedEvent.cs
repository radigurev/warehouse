namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Production.API when a production order transitions to Completed.
/// Notification event — no Inventory side-effect — for future Quality / Planning subscribers.
/// </summary>
public sealed record ProductionOrderCompletedEvent : ICorrelatedEvent
{
    /// <summary>Gets the production order ID.</summary>
    public required int ProductionOrderId { get; init; }

    /// <summary>Gets the production order number.</summary>
    public required string ProductionOrderNumber { get; init; }

    /// <summary>Gets the parent product ID (finished good).</summary>
    public required int ParentProductId { get; init; }

    /// <summary>Gets the planned output quantity.</summary>
    public required decimal PlannedOutputQuantity { get; init; }

    /// <summary>Gets the cumulative actual output quantity at completion time.</summary>
    public required decimal ActualOutputQuantity { get; init; }

    /// <summary>Gets the user who completed the order.</summary>
    public required int CompletedByUserId { get; init; }

    /// <summary>Gets the UTC completion timestamp.</summary>
    public required DateTime CompletedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
