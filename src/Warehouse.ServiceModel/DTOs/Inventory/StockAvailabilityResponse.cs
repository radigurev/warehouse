namespace Warehouse.ServiceModel.DTOs.Inventory;

/// <summary>
/// Warehouse-wide available stock aggregate for a single product. The total is summed across
/// every storage location within the warehouse with no location filter applied; location pinning
/// belongs to the reservation/pick step, not the availability gate (CHG-ENH-007 §2.3 B13).
/// </summary>
public sealed record StockAvailabilityResponse
{
    /// <summary>
    /// Gets the warehouse identifier the availability was computed for.
    /// </summary>
    public required int WarehouseId { get; init; }

    /// <summary>
    /// Gets the product identifier the availability was computed for.
    /// </summary>
    public required int ProductId { get; init; }

    /// <summary>
    /// Gets the warehouse-wide total available quantity for the product (sum of
    /// <c>QuantityOnHand - QuantityReserved</c> across all storage locations).
    /// Zero is a valid result and is returned when the (warehouseId, productId) pair has
    /// no stock-level rows — callers MUST treat that as "zero available", not as "not found".
    /// </summary>
    public required decimal TotalAvailableQuantity { get; init; }
}
