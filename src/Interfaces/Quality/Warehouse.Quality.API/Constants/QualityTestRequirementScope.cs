namespace Warehouse.Quality.API.Constants;

/// <summary>
/// String constants representing the consumer trigger scope at which a
/// <c>ProductQualityTestRequirement</c> applies. Stored on the entity as a string
/// column (case-sensitive). Per CHG-FEAT-010 §1.
/// </summary>
public static class QualityTestRequirementScope
{
    /// <summary>The requirement applies only when an inspection is triggered by a goods-receipt event.</summary>
    public const string GoodsReceipt = "GoodsReceipt";

    /// <summary>The requirement applies only when an inspection is triggered by a production-output event.</summary>
    public const string ProductionOutput = "ProductionOutput";

    /// <summary>The requirement applies to both goods-receipt and production-output triggers.</summary>
    public const string Both = "Both";

    /// <summary>
    /// Returns whether the supplied string is one of the three permitted scope values
    /// (case-sensitive match).
    /// </summary>
    public static bool IsValid(string? value)
    {
        return value is GoodsReceipt or ProductionOutput or Both;
    }
}
