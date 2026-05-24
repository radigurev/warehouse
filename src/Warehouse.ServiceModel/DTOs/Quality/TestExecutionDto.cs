namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// DTO representation of a test execution (immutable record).
/// </summary>
public sealed record TestExecutionDto
{
    /// <summary>Gets the execution ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the parent inspection order ID.</summary>
    public required int InspectionOrderId { get; init; }

    /// <summary>Gets the parent inspection line ID.</summary>
    public required int InspectionLineId { get; init; }

    /// <summary>Gets the snapshotted quality-test ID.</summary>
    public required int QualityTestId { get; init; }

    /// <summary>Gets the snapshotted measurement kind.</summary>
    public required string MeasurementKindSnapshot { get; init; }

    /// <summary>Gets the optional recorded numeric value.</summary>
    public decimal? NumericValue { get; init; }

    /// <summary>Gets the optional recorded boolean value.</summary>
    public bool? BooleanValue { get; init; }

    /// <summary>Gets the optional visual pass/fail flag.</summary>
    public bool? VisualPassed { get; init; }

    /// <summary>Gets the auto-evaluated outcome (Passed, Failed, Inconclusive).</summary>
    public required string Outcome { get; init; }

    /// <summary>Gets the optional notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the UTC execution timestamp.</summary>
    public required DateTime ExecutedAtUtc { get; init; }

    /// <summary>Gets the user who executed the test.</summary>
    public required int ExecutedByUserId { get; init; }
}
