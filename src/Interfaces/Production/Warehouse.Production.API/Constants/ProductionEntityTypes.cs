namespace Warehouse.Production.API.Constants;

/// <summary>
/// Entity-type discriminator constants used on production audit events.
/// </summary>
public static class ProductionEntityTypes
{
    /// <summary>Discriminator for production order entities.</summary>
    public const string ProductionOrder = "ProductionOrder";

    /// <summary>Discriminator for material consumption entities.</summary>
    public const string MaterialConsumption = "MaterialConsumption";

    /// <summary>Discriminator for production output entities.</summary>
    public const string ProductionOutput = "ProductionOutput";

    /// <summary>Discriminator for work-center entities.</summary>
    public const string WorkCenter = "WorkCenter";
}
