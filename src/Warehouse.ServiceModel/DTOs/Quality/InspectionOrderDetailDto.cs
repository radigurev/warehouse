namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// Full DTO representation of an inspection order with lines and aggregate metadata.
/// </summary>
public sealed record InspectionOrderDetailDto
{
    /// <summary>Gets the inspection order ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the inspection order number.</summary>
    public required string InspectionOrderNumber { get; init; }

    /// <summary>Gets the trigger source (Manual, GoodsReceipt, ProductionOutput).</summary>
    public required string TriggerSource { get; init; }

    /// <summary>Gets the optional source reference type.</summary>
    public string? SourceReferenceType { get; init; }

    /// <summary>Gets the optional source reference ID.</summary>
    public int? SourceReferenceId { get; init; }

    /// <summary>Gets the optional source reference number.</summary>
    public string? SourceReferenceNumber { get; init; }

    /// <summary>Gets the optional consumer-side idempotency key.</summary>
    public string? SourceEventId { get; init; }

    /// <summary>Gets the warehouse ID.</summary>
    public required int WarehouseId { get; init; }

    /// <summary>Gets the current status.</summary>
    public required string Status { get; init; }

    /// <summary>Gets the aggregate result (Pending, Passed, Failed, Inconclusive).</summary>
    public required string AggregateResult { get; init; }

    /// <summary>Gets the optional notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the UTC creation timestamp.</summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>Gets the user who created this order.</summary>
    public required int CreatedByUserId { get; init; }

    /// <summary>Gets the optional UTC start timestamp.</summary>
    public DateTime? StartedAtUtc { get; init; }

    /// <summary>Gets the optional UTC completion timestamp.</summary>
    public DateTime? CompletedAtUtc { get; init; }

    /// <summary>Gets the optional UTC close timestamp.</summary>
    public DateTime? ClosedAtUtc { get; init; }

    /// <summary>Gets the optional UTC cancellation timestamp.</summary>
    public DateTime? CancelledAtUtc { get; init; }

    /// <summary>Gets the inspection lines.</summary>
    public required IReadOnlyList<InspectionLineDto> Lines { get; init; }
}
