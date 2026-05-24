using Warehouse.Common.Interfaces;

namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Immutable record of a single test execution against an <see cref="InspectionLine"/>.
/// Maps to ISA-95 Part 3 §6.6 Quality Test Result. Append-only — no PUT/PATCH/DELETE exposed.
/// </summary>
public sealed class TestExecution : IEntity
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the parent inspection order ID.</summary>
    public int InspectionOrderId { get; set; }

    /// <summary>Gets or sets the parent inspection line ID.</summary>
    public int InspectionLineId { get; set; }

    /// <summary>Gets or sets the snapshotted quality-test ID.</summary>
    public int QualityTestId { get; set; }

    /// <summary>Gets or sets the snapshotted measurement kind (Numeric, Boolean, Visual).</summary>
    public required string MeasurementKindSnapshot { get; set; }

    /// <summary>Gets or sets the optional recorded numeric value (Numeric kind).</summary>
    public decimal? NumericValue { get; set; }

    /// <summary>Gets or sets the optional recorded boolean value (Boolean kind).</summary>
    public bool? BooleanValue { get; set; }

    /// <summary>Gets or sets the optional visual pass/fail flag (Visual kind).</summary>
    public bool? VisualPassed { get; set; }

    /// <summary>Gets or sets the auto-evaluated outcome (Passed, Failed, Inconclusive).</summary>
    public required string Outcome { get; set; }

    /// <summary>Gets or sets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; set; }

    /// <summary>Gets or sets the UTC execution timestamp.</summary>
    public DateTime ExecutedAtUtc { get; set; }

    /// <summary>Gets or sets the user who executed the test.</summary>
    public int ExecutedByUserId { get; set; }

    /// <summary>Gets or sets the navigation reference to the parent inspection line.</summary>
    public InspectionLine InspectionLine { get; set; } = null!;

    /// <summary>Gets or sets the navigation reference to the parent inspection order (denormalized for query convenience).</summary>
    public InspectionOrder InspectionOrder { get; set; } = null!;
}
