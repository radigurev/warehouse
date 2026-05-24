namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Quality test measurement kinds (stored as nvarchar in the database).
/// </summary>
public static class QualityMeasurementKind
{
    /// <summary>Numeric measurement with inclusive Min/Max acceptance bounds.</summary>
    public const string Numeric = "Numeric";

    /// <summary>Boolean measurement with an expected true/false value.</summary>
    public const string Boolean = "Boolean";

    /// <summary>Visual inspection (pass/fail with optional notes).</summary>
    public const string Visual = "Visual";
}
