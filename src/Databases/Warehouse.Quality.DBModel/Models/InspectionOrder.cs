using Warehouse.Common.Interfaces;

namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Represents an inspection order (Quality Test Request) with status lifecycle and inspection lines.
/// Maps to ISA-95 Part 3 §6.6 Quality Test Request.
/// </summary>
public sealed class InspectionOrder : IEntity
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the unique inspection order number (format: QI-YYYYMMDD-NNNN).</summary>
    public required string InspectionOrderNumber { get; set; }

    /// <summary>Gets or sets the trigger source (Manual, GoodsReceipt, ProductionOutput).</summary>
    public required string TriggerSource { get; set; }

    /// <summary>Gets or sets the optional source reference type (GoodsReceipt, ProductionOrder).</summary>
    public string? SourceReferenceType { get; set; }

    /// <summary>Gets or sets the optional source reference ID (e.g., GoodsReceiptId, ProductionOrderId).</summary>
    public int? SourceReferenceId { get; set; }

    /// <summary>Gets or sets the optional denormalized source reference number for display.</summary>
    public string? SourceReferenceNumber { get; set; }

    /// <summary>Gets or sets the optional consumer-side idempotency key (e.g., "GoodsReceiptLine:42").</summary>
    public string? SourceEventId { get; set; }

    /// <summary>Gets or sets the destination warehouse ID (cross-schema ref to inventory.Warehouses).</summary>
    public int WarehouseId { get; set; }

    /// <summary>Gets or sets the current status (Draft, InProgress, Completed, Closed, Cancelled).</summary>
    public required string Status { get; set; }

    /// <summary>Gets or sets the aggregate result (Pending, Passed, Failed, Inconclusive).</summary>
    public required string AggregateResult { get; set; }

    /// <summary>Gets or sets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Gets or sets the user who created this order.</summary>
    public int CreatedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC modification timestamp.</summary>
    public DateTime? ModifiedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who last modified this order.</summary>
    public int? ModifiedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC start timestamp.</summary>
    public DateTime? StartedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who started this order.</summary>
    public int? StartedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC completion timestamp.</summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who completed this order.</summary>
    public int? CompletedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC close timestamp.</summary>
    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who closed this order.</summary>
    public int? ClosedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC cancellation timestamp.</summary>
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who cancelled this order.</summary>
    public int? CancelledByUserId { get; set; }

    /// <summary>Gets or sets the navigation collection of inspection lines.</summary>
    public ICollection<InspectionLine> Lines { get; set; } = [];

    /// <summary>Gets or sets the navigation collection of test executions on this order.</summary>
    public ICollection<TestExecution> TestExecutions { get; set; } = [];
}
