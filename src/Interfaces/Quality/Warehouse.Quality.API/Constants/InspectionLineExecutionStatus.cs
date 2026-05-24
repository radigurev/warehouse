namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Inspection line execution status values.
/// </summary>
public static class InspectionLineExecutionStatus
{
    /// <summary>No execution has been recorded yet.</summary>
    public const string Pending = "Pending";

    /// <summary>At least one execution has been recorded but the line is not yet considered final.</summary>
    public const string InProgress = "InProgress";

    /// <summary>The latest execution provides a terminal result for this line.</summary>
    public const string Completed = "Completed";
}
