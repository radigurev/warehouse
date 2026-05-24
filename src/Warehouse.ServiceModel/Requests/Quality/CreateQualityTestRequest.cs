namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for creating a new quality test definition.
/// </summary>
public sealed record CreateQualityTestRequest
{
    /// <summary>Gets the optional test code (auto-generated via the QT sequence when omitted).</summary>
    public string? Code { get; init; }

    /// <summary>Gets the test name (1–200 characters).</summary>
    public required string Name { get; init; }

    /// <summary>Gets the optional description (max 2000 characters).</summary>
    public string? Description { get; init; }

    /// <summary>Gets the measurement kind (Numeric, Boolean, Visual).</summary>
    public required string MeasurementKind { get; init; }

    /// <summary>Gets the optional unit of measure (only meaningful for Numeric; max 20 characters).</summary>
    public string? UnitOfMeasure { get; init; }

    /// <summary>Gets the JSON acceptance-criteria payload (shape per measurement kind).</summary>
    public required string AcceptanceCriteriaJson { get; init; }
}
