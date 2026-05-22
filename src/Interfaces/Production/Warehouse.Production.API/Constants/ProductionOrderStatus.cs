namespace Warehouse.Production.API.Constants;

/// <summary>
/// Production order status values (stored as nvarchar in the database).
/// </summary>
public static class ProductionOrderStatus
{
    /// <summary>The order is editable and has not yet been released.</summary>
    public const string Draft = "Draft";

    /// <summary>The order has been released to the shop floor.</summary>
    public const string Released = "Released";

    /// <summary>Material consumption / output recording has started.</summary>
    public const string InProgress = "InProgress";

    /// <summary>Cumulative output meets or exceeds planned output.</summary>
    public const string Completed = "Completed";

    /// <summary>Administrative close after Quality and reporting are done.</summary>
    public const string Closed = "Closed";

    /// <summary>The order has been cancelled with no material movements recorded.</summary>
    public const string Cancelled = "Cancelled";
}
