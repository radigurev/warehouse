using Warehouse.Common.Interfaces;

namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Represents a quality test definition (master data) with measurement kind, acceptance criteria,
/// version, and status. Maps to ISA-95 Part 3 §6.6 Quality Test Definition.
/// </summary>
public sealed class QualityTest : IEntity
{
    /// <summary>Gets or sets the auto-incrementing primary key.</summary>
    public int Id { get; set; }

    /// <summary>Gets or sets the test code (unique together with Version).</summary>
    public required string Code { get; set; }

    /// <summary>Gets or sets the version number for this test code.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the test name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the optional description (max 2000 characters).</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the measurement kind (Numeric, Boolean, Visual).</summary>
    public required string MeasurementKind { get; set; }

    /// <summary>Gets or sets the optional unit of measure (only meaningful for Numeric).</summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>Gets or sets the discriminated acceptance-criteria payload as JSON.</summary>
    public required string AcceptanceCriteriaJson { get; set; }

    /// <summary>Gets or sets the current status (Draft, Active, Retired).</summary>
    public required string Status { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Gets or sets the user who created this test.</summary>
    public int CreatedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC modification timestamp.</summary>
    public DateTime? ModifiedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who last modified this test.</summary>
    public int? ModifiedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC activation timestamp.</summary>
    public DateTime? ActivatedAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who activated this test.</summary>
    public int? ActivatedByUserId { get; set; }

    /// <summary>Gets or sets the optional UTC retirement timestamp.</summary>
    public DateTime? RetiredAtUtc { get; set; }

    /// <summary>Gets or sets the optional user who retired this test.</summary>
    public int? RetiredByUserId { get; set; }
}
