namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// DTO representation of an inspection line.
/// </summary>
public sealed record InspectionLineDto
{
    /// <summary>Gets the line ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the parent inspection order ID.</summary>
    public required int InspectionOrderId { get; init; }

    /// <summary>Gets the foreign key to the quality test.</summary>
    public required int QualityTestId { get; init; }

    /// <summary>Gets the snapshotted quality-test code.</summary>
    public required string QualityTestCode { get; init; }

    /// <summary>Gets the snapshotted quality-test version.</summary>
    public required int QualityTestVersion { get; init; }

    /// <summary>Gets the measurement kind (Numeric, Boolean, Visual).</summary>
    public required string MeasurementKind { get; init; }

    /// <summary>Gets the product ID.</summary>
    public required int ProductId { get; init; }

    /// <summary>Gets the optional batch ID.</summary>
    public int? BatchId { get; init; }

    /// <summary>Gets the optional storage location ID.</summary>
    public int? LocationId { get; init; }

    /// <summary>Gets the sampled quantity.</summary>
    public required decimal SampledQuantity { get; init; }

    /// <summary>Gets the execution status (Pending, InProgress, Completed).</summary>
    public required string ExecutionStatus { get; init; }

    /// <summary>Gets the latest line result.</summary>
    public required string LineResult { get; init; }

    /// <summary>Gets the optional line notes.</summary>
    public string? Notes { get; init; }

    /// <summary>Gets the UTC creation timestamp.</summary>
    public required DateTime CreatedAtUtc { get; init; }
}
