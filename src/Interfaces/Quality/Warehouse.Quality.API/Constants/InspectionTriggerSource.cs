namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Inspection order trigger source values.
/// </summary>
public static class InspectionTriggerSource
{
    /// <summary>The order was created manually via the API.</summary>
    public const string Manual = "Manual";

    /// <summary>The order was auto-created from a GoodsReceiptCompletedEvent consumer.</summary>
    public const string GoodsReceipt = "GoodsReceipt";

    /// <summary>The order was auto-created from a ProductionOutputEvent consumer.</summary>
    public const string ProductionOutput = "ProductionOutput";
}
