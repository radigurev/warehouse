namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Quality.API when a quality hold is placed.
/// Event naming: Quality.QualityHold.Placed. See SDD-QUAL-001 §2.7.4.
/// </summary>
public sealed record QualityHoldPlacedEvent : ICorrelatedEvent
{
    /// <summary>Gets the quality hold ID.</summary>
    public required int QualityHoldId { get; init; }

    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the batch ID.</summary>
    public required int BatchId { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the optional storage location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the reason text.</summary>
    public required string Reason { get; init; }

    /// <summary>Gets the optional inspection-order back-reference.</summary>
    public int? InspectionOrderId { get; init; }

    /// <summary>Gets the user who placed the hold.</summary>
    public required int PlacedByUserId { get; init; }

    /// <summary>Gets the UTC timestamp when the hold was placed.</summary>
    public required DateTime PlacedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
