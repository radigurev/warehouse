namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Quality test status values.
/// </summary>
public static class QualityTestStatus
{
    /// <summary>The test is editable and has not yet been activated.</summary>
    public const string Draft = "Draft";

    /// <summary>The test is active and may be referenced by inspection lines.</summary>
    public const string Active = "Active";

    /// <summary>The test is retired and may not be referenced by new inspection lines.</summary>
    public const string Retired = "Retired";
}
