namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Quality.API when an inspection order is created (manual or consumer-driven).
/// Event naming: Quality.InspectionOrder.Created. See SDD-QUAL-001 §2.7.1.
/// </summary>
public sealed record QualityInspectionCreatedEvent : ICorrelatedEvent
{
    /// <summary>Gets the inspection order ID.</summary>
    public required int InspectionOrderId { get; init; }

    /// <summary>Gets the inspection order number.</summary>
    public required string InspectionOrderNumber { get; init; }

    /// <summary>Gets the trigger source (Manual / GoodsReceipt / ProductionOutput).</summary>
    public required string TriggerSource { get; init; }

    /// <summary>Gets the optional source reference type (GoodsReceipt / ProductionOrder).</summary>
    public string? SourceReferenceType { get; init; }

    /// <summary>Gets the optional source reference ID.</summary>
    public int? SourceReferenceId { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the user who created the order.</summary>
    public required int CreatedByUserId { get; init; }

    /// <summary>Gets the UTC creation timestamp.</summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
