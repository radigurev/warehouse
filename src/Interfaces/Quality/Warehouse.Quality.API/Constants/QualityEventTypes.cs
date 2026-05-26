namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Quality event-type constants for the immutable quality audit log.
/// </summary>
public static class QualityEventTypes
{
    /// <summary>A quality test was created.</summary>
    public const string QualityTestCreated = "QualityTestCreated";

    /// <summary>A quality test was updated.</summary>
    public const string QualityTestUpdated = "QualityTestUpdated";

    /// <summary>A quality test was activated.</summary>
    public const string QualityTestActivated = "QualityTestActivated";

    /// <summary>A quality test was retired.</summary>
    public const string QualityTestRetired = "QualityTestRetired";

    /// <summary>A new version of a quality test was created.</summary>
    public const string QualityTestNewVersionCreated = "QualityTestNewVersionCreated";

    /// <summary>An inspection order was created.</summary>
    public const string InspectionOrderCreated = "InspectionOrderCreated";

    /// <summary>An inspection line was added.</summary>
    public const string InspectionLineAdded = "InspectionLineAdded";

    /// <summary>An inspection line was updated.</summary>
    public const string InspectionLineUpdated = "InspectionLineUpdated";

    /// <summary>An inspection line was removed.</summary>
    public const string InspectionLineRemoved = "InspectionLineRemoved";

    /// <summary>An inspection order was started.</summary>
    public const string InspectionOrderStarted = "InspectionOrderStarted";

    /// <summary>An inspection order was completed.</summary>
    public const string InspectionOrderCompleted = "InspectionOrderCompleted";

    /// <summary>An inspection order was closed.</summary>
    public const string InspectionOrderClosed = "InspectionOrderClosed";

    /// <summary>An inspection order was cancelled.</summary>
    public const string InspectionOrderCancelled = "InspectionOrderCancelled";

    /// <summary>A test execution was recorded.</summary>
    public const string TestExecuted = "TestExecuted";

    /// <summary>A quality hold was placed.</summary>
    public const string QualityHoldPlaced = "QualityHoldPlaced";

    /// <summary>A quality hold was released.</summary>
    public const string QualityHoldReleased = "QualityHoldReleased";

    /// <summary>A product-to-quality-test requirement was linked (CHG-FEAT-010).</summary>
    public const string RequirementLinked = "ProductQualityTestRequirementLinked";

    /// <summary>A product-to-quality-test requirement was unlinked (soft-deleted) (CHG-FEAT-010).</summary>
    public const string RequirementUnlinked = "ProductQualityTestRequirementUnlinked";
}
