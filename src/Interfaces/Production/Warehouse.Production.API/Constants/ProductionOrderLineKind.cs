namespace Warehouse.Production.API.Constants;

/// <summary>
/// Production order line kind values (stored as nvarchar in the database).
/// </summary>
public static class ProductionOrderLineKind
{
    /// <summary>Raw material to consume.</summary>
    public const string Input = "Input";

    /// <summary>Finished good produced by the order (exactly one per MO).</summary>
    public const string Output = "Output";
}
