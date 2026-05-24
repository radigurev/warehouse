namespace Warehouse.ServiceModel.DTOs.Quality;

/// <summary>
/// DTO representation of a <c>QualityTest</c>.
/// </summary>
public sealed record QualityTestDto
{
    /// <summary>Gets the test ID.</summary>
    public required int Id { get; init; }

    /// <summary>Gets the unique test code.</summary>
    public required string Code { get; init; }

    /// <summary>Gets the version number.</summary>
    public required int Version { get; init; }

    /// <summary>Gets the test name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the optional description.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the measurement kind (Numeric, Boolean, Visual).</summary>
    public required string MeasurementKind { get; init; }

    /// <summary>Gets the optional unit of measure.</summary>
    public string? UnitOfMeasure { get; init; }

    /// <summary>Gets the JSON acceptance-criteria payload.</summary>
    public required string AcceptanceCriteriaJson { get; init; }

    /// <summary>Gets the current status (Draft, Active, Retired).</summary>
    public required string Status { get; init; }

    /// <summary>Gets the UTC creation timestamp.</summary>
    public required DateTime CreatedAtUtc { get; init; }

    /// <summary>Gets the user who created this test.</summary>
    public required int CreatedByUserId { get; init; }

    /// <summary>Gets the optional UTC modification timestamp.</summary>
    public DateTime? ModifiedAtUtc { get; init; }

    /// <summary>Gets the optional UTC activation timestamp.</summary>
    public DateTime? ActivatedAtUtc { get; init; }

    /// <summary>Gets the optional UTC retirement timestamp.</summary>
    public DateTime? RetiredAtUtc { get; init; }
}
