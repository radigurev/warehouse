namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Test execution outcome values (also used as inspection-line result and inspection-order aggregate result).
/// </summary>
public static class TestExecutionOutcome
{
    /// <summary>No execution recorded / aggregate not yet evaluated.</summary>
    public const string Pending = "Pending";

    /// <summary>The execution satisfied the acceptance criteria.</summary>
    public const string Passed = "Passed";

    /// <summary>The execution failed the acceptance criteria.</summary>
    public const string Failed = "Failed";

    /// <summary>The execution could not produce a definitive pass/fail (Visual only in v1).</summary>
    public const string Inconclusive = "Inconclusive";
}
