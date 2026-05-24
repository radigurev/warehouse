namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Quality.API IN ADDITION TO <see cref="QualityInspectionCompletedEvent"/> when the
/// aggregate result is Failed or Inconclusive. Notification-only — no consumer wiring in v1.
/// Event naming: Quality.InspectionOrder.Failed. See SDD-QUAL-001 §2.7.3.
/// </summary>
public sealed record QualityInspectionFailedEvent : ICorrelatedEvent
{
    /// <summary>Gets the inspection order ID.</summary>
    public required int InspectionOrderId { get; init; }

    /// <summary>Gets the inspection order number.</summary>
    public required string InspectionOrderNumber { get; init; }

    /// <summary>Gets the aggregate result (Failed / Inconclusive).</summary>
    public required string Result { get; init; }

    /// <summary>Gets the snapshot collection of failed / inconclusive inspection-line outcomes.</summary>
    public required IReadOnlyList<QualityInspectionFailedLine> FailedLineSnapshots { get; init; }

    /// <summary>Gets the UTC completion timestamp.</summary>
    public required DateTime CompletedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}

/// <summary>
/// Snapshot of a failed / inconclusive inspection line on a published <see cref="QualityInspectionFailedEvent"/>.
/// </summary>
public sealed record QualityInspectionFailedLine
{
    /// <summary>Gets the snapshotted quality test code.</summary>
    public required string QualityTestCode { get; init; }

    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the optional batch ID.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the latest outcome (Failed / Inconclusive).</summary>
    public required string Outcome { get; init; }

    /// <summary>Gets the optional recorded numeric value.</summary>
    public decimal? NumericValue { get; init; }

    /// <summary>Gets the optional recorded boolean value.</summary>
    public bool? BooleanValue { get; init; }

    /// <summary>Gets the optional visual pass/fail flag.</summary>
    public bool? VisualPassed { get; init; }

    /// <summary>Gets the optional notes attached to the latest execution.</summary>
    public string? Notes { get; init; }
}
