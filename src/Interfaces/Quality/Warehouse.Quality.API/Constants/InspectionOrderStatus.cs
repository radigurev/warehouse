namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Inspection order status values.
/// </summary>
public static class InspectionOrderStatus
{
    /// <summary>The order is editable and has not yet been started.</summary>
    public const string Draft = "Draft";

    /// <summary>The order is being executed; test executions may be recorded.</summary>
    public const string InProgress = "InProgress";

    /// <summary>All inspection lines have been executed and the order is complete.</summary>
    public const string Completed = "Completed";

    /// <summary>Administrative close after completion.</summary>
    public const string Closed = "Closed";

    /// <summary>The order has been cancelled without producing results.</summary>
    public const string Cancelled = "Cancelled";
}
