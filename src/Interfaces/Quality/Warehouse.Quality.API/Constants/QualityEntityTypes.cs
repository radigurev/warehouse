namespace Warehouse.Quality.API.Constants;

/// <summary>
/// Quality entity-type constants used for the audit log.
/// </summary>
public static class QualityEntityTypes
{
    /// <summary>QualityTest entity.</summary>
    public const string QualityTest = "QualityTest";

    /// <summary>InspectionOrder entity.</summary>
    public const string InspectionOrder = "InspectionOrder";

    /// <summary>InspectionLine entity.</summary>
    public const string InspectionLine = "InspectionLine";

    /// <summary>TestExecution entity.</summary>
    public const string TestExecution = "TestExecution";

    /// <summary>QualityHold entity.</summary>
    public const string QualityHold = "QualityHold";

    /// <summary>ProductQualityTestRequirement entity (CHG-FEAT-010).</summary>
    public const string ProductQualityTestRequirement = "ProductQualityTestRequirement";
}
