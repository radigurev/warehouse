namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Quality hold status values.
/// </summary>
public static class QualityHoldStatus
{
    /// <summary>The hold is active and (in v1) is advisory-only.</summary>
    public const string Active = "Active";

    /// <summary>The hold has been released.</summary>
    public const string Released = "Released";
}
