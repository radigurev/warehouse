using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Inventory;

namespace Warehouse.ServiceModel.Clients;

/// <summary>
/// Typed HTTP client contract for cross-service inventory lookups (Inventory.API). Implementations
/// MUST be registered via <c>AddWarehouseHttpClient&lt;IInventoryClient, InventoryClient&gt;(baseAddress, forwardBearerToken: true)</c>
/// so JWT propagation, correlation IDs, and Polly resilience are inherited from the shared extension.
/// See CHG-ENH-007 §7.1.
/// </summary>
public interface IInventoryClient
{
    /// <summary>
    /// Resolves a warehouse by identifier via <c>GET /api/v1/warehouses/{id}</c> on Inventory.API.
    /// Returns <see cref="Result{T}.Failure"/> with <c>INVALID_WAREHOUSE</c> on 404 and
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures.
    /// </summary>
    Task<Result<WarehouseDetailDto>> GetWarehouseByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Resolves a product by identifier via <c>GET /api/v1/products/{id}</c> on Inventory.API.
    /// Returns <see cref="Result{T}.Failure"/> with <c>INVALID_PRODUCT</c> on 404 and
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures.
    /// </summary>
    Task<Result<ProductDetailDto>> GetProductByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the warehouse-wide total available quantity for a product, aggregated across all
    /// storage locations within the warehouse. No location filter is applied — location pinning
    /// belongs to the reservation/pick step, not the availability gate. A zero result is a valid
    /// success response and indicates "zero available", not "not found". See CHG-ENH-007 §2.3 B13.
    /// </summary>
    Task<Result<StockAvailabilityResponse>> GetAvailableStockAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Resolves a bill of materials by identifier via <c>GET /api/v1/bom/{id}</c> on Inventory.API.
    /// Returns <see cref="Result{T}.Failure"/> with <c>BOM_NOT_FOUND</c> on 404 and
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures.
    /// </summary>
    Task<Result<BomDetailDto>> GetBomByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Resolves a storage location by identifier via <c>GET /api/v1/storage-locations/{id}</c> on Inventory.API.
    /// Returns <see cref="Result{T}.Failure"/> with <c>LOCATION_NOT_FOUND</c> on 404 and
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures.
    /// </summary>
    Task<Result<StorageLocationDto>> GetLocationByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Resolves a batch by identifier via <c>GET /api/v1/batches/{id}</c> on Inventory.API.
    /// Returns <see cref="Result{T}.Failure"/> with <c>BATCH_NOT_FOUND</c> on 404 and
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures.
    /// </summary>
    Task<Result<BatchDto>> GetBatchByIdAsync(int id, CancellationToken cancellationToken);
}
