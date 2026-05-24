namespace Warehouse.ServiceModel.Requests.Quality;

/// <summary>
/// Request payload for recording a single test execution against an inspection line. Exactly one
/// of <see cref="NumericValue"/>, <see cref="BooleanValue"/>, or <see cref="VisualPassed"/> MUST be
/// supplied, and it MUST match the linked test's measurement kind.
/// </summary>
public sealed record RecordTestExecutionRequest
{
    /// <summary>Gets the optional numeric value (Numeric kind).</summary>
    public decimal? NumericValue { get; init; }

    /// <summary>Gets the optional boolean value (Boolean kind).</summary>
    public bool? BooleanValue { get; init; }

    /// <summary>Gets the optional visual pass/fail flag (Visual kind).</summary>
    public bool? VisualPassed { get; init; }

    /// <summary>
    /// Gets the optional client-supplied outcome override. Only valid for Visual kind, and only the
    /// value "Inconclusive" is accepted (requires non-empty <see cref="Notes"/>).
    /// </summary>
    public string? Outcome { get; init; }

    /// <summary>Gets the optional notes (max 2000 characters).</summary>
    public string? Notes { get; init; }
}
