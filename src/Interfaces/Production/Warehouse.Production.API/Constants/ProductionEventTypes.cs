namespace Warehouse.Production.API.Constants;

/// <summary>
/// Production event-type constants used by the production audit log.
/// </summary>
public static class ProductionEventTypes
{
    /// <summary>A production order was created.</summary>
    public const string ProductionOrderCreated = "ProductionOrderCreated";

    /// <summary>A production order was released.</summary>
    public const string ProductionOrderReleased = "ProductionOrderReleased";

    /// <summary>A production order was started.</summary>
    public const string ProductionOrderStarted = "ProductionOrderStarted";

    /// <summary>A production order was completed.</summary>
    public const string ProductionOrderCompleted = "ProductionOrderCompleted";

    /// <summary>A production order was closed.</summary>
    public const string ProductionOrderClosed = "ProductionOrderClosed";

    /// <summary>A production order was cancelled.</summary>
    public const string ProductionOrderCancelled = "ProductionOrderCancelled";

    /// <summary>A material consumption was recorded.</summary>
    public const string MaterialConsumed = "MaterialConsumed";

    /// <summary>A finished-goods output was recorded.</summary>
    public const string ProductionOutputRecorded = "ProductionOutputRecorded";

    /// <summary>A work center was created.</summary>
    public const string WorkCenterCreated = "WorkCenterCreated";

    /// <summary>A work center was updated.</summary>
    public const string WorkCenterUpdated = "WorkCenterUpdated";

    /// <summary>A work center was deactivated.</summary>
    public const string WorkCenterDeactivated = "WorkCenterDeactivated";

    /// <summary>A work center was hard-deleted.</summary>
    public const string WorkCenterDeleted = "WorkCenterDeleted";
}
