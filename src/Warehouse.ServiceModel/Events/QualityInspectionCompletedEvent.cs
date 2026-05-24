namespace Warehouse.ServiceModel.Events;

/// <summary>
/// Published by Quality.API when an inspection order transitions to Completed (regardless of result).
/// Event naming: Quality.InspectionOrder.Completed. See SDD-QUAL-001 §2.7.2.
/// </summary>
public sealed record QualityInspectionCompletedEvent : ICorrelatedEvent
{
    /// <summary>Gets the inspection order ID.</summary>
    public required int InspectionOrderId { get; init; }

    /// <summary>Gets the inspection order number.</summary>
    public required string InspectionOrderNumber { get; init; }

    /// <summary>Gets the aggregate result (Passed / Failed / Inconclusive).</summary>
    public required string Result { get; init; }

    /// <summary>Gets the total number of inspection lines on the order.</summary>
    public required int LineCount { get; init; }

    /// <summary>Gets the number of inspection lines whose latest execution outcome was Failed.</summary>
    public required int FailedLineCount { get; init; }

    /// <summary>Gets the user who completed the order.</summary>
    public required int CompletedByUserId { get; init; }

    /// <summary>Gets the UTC completion timestamp.</summary>
    public required DateTime CompletedAtUtc { get; init; }

    /// <inheritdoc />
    public string? CorrelationId { get; set; }
}
