namespace Warehouse.ServiceModel.Requests.Inventory;

/// <summary>
/// Query request for the warehouse-wide stock availability lookup (CHG-ENH-007 §7.2.1).
/// Both identifiers MUST be greater than zero; malformed input is rejected with
/// <c>INVALID_WAREHOUSE</c> / <c>INVALID_PRODUCT</c> error codes.
/// </summary>
public sealed record GetStockAvailabilityRequest
{
    /// <summary>
    /// Gets the warehouse identifier whose locations are aggregated.
    /// </summary>
    public int WarehouseId { get; init; }

    /// <summary>
    /// Gets the product identifier whose available quantity is summed.
    /// </summary>
    public int ProductId { get; init; }
}
