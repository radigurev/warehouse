using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Polly.CircuitBreaker;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Inventory;

namespace Warehouse.Infrastructure.Clients;

/// <summary>
/// Default <see cref="IInventoryClient"/> implementation backed by a typed
/// <see cref="HttpClient"/> registered via <c>AddWarehouseHttpClient</c>. Polly retry/circuit
/// breaker/timeout policies and correlation ID + JWT forwarding are attached by the registration
/// extension; this class only translates HTTP outcomes into <see cref="Result{T}"/> values.
/// </summary>
public sealed class InventoryClient : IInventoryClient
{
    private const string DownstreamName = "Inventory";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a new instance with the typed HTTP client injected by the framework.
    /// </summary>
    public InventoryClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public Task<Result<WarehouseDetailDto>> GetWarehouseByIdAsync(int id, CancellationToken cancellationToken)
        => GetEntityAsync<WarehouseDetailDto>(
            $"api/v1/warehouses/{id}",
            notFoundErrorCode: InventoryErrorCodes.InvalidWarehouse,
            notFoundStatusCode: (int)HttpStatusCode.BadRequest,
            notFoundMessage: $"Warehouse {id} does not exist.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<ProductDetailDto>> GetProductByIdAsync(int id, CancellationToken cancellationToken)
        => GetEntityAsync<ProductDetailDto>(
            $"api/v1/products/{id}",
            notFoundErrorCode: InventoryErrorCodes.InvalidProduct,
            notFoundStatusCode: (int)HttpStatusCode.BadRequest,
            notFoundMessage: $"Product {id} does not exist.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<BomDetailDto>> GetBomByIdAsync(int id, CancellationToken cancellationToken)
        => GetEntityAsync<BomDetailDto>(
            $"api/v1/bom/{id}",
            notFoundErrorCode: InventoryErrorCodes.BomNotFound,
            notFoundStatusCode: (int)HttpStatusCode.NotFound,
            notFoundMessage: $"Bill of materials {id} does not exist.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<StorageLocationDto>> GetLocationByIdAsync(int id, CancellationToken cancellationToken)
        => GetEntityAsync<StorageLocationDto>(
            $"api/v1/storage-locations/{id}",
            notFoundErrorCode: InventoryErrorCodes.LocationNotFound,
            notFoundStatusCode: (int)HttpStatusCode.NotFound,
            notFoundMessage: $"Storage location {id} does not exist.",
            cancellationToken);

    /// <inheritdoc />
    public Task<Result<BatchDto>> GetBatchByIdAsync(int id, CancellationToken cancellationToken)
        => GetEntityAsync<BatchDto>(
            $"api/v1/batches/{id}",
            notFoundErrorCode: InventoryErrorCodes.BatchNotFound,
            notFoundStatusCode: (int)HttpStatusCode.NotFound,
            notFoundMessage: $"Batch {id} does not exist.",
            cancellationToken);

    /// <inheritdoc />
    public async Task<Result<StockAvailabilityResponse>> GetAvailableStockAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(
                    $"api/v1/stock-levels/availability?warehouseId={warehouseId}&productId={productId}",
                    cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return ServiceUnavailable<StockAvailabilityResponse>();

            if (!response.IsSuccessStatusCode)
                return ServiceUnavailable<StockAvailabilityResponse>();

            StockAvailabilityResponse? dto = await response.Content
                .ReadFromJsonAsync<StockAvailabilityResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return dto is null
                ? ServiceUnavailable<StockAvailabilityResponse>()
                : Result<StockAvailabilityResponse>.Success(dto);
        }
        catch (BrokenCircuitException)
        {
            return ServiceUnavailable<StockAvailabilityResponse>();
        }
        catch (HttpRequestException)
        {
            return ServiceUnavailable<StockAvailabilityResponse>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServiceUnavailable<StockAvailabilityResponse>();
        }
    }

    private async Task<Result<T>> GetEntityAsync<T>(
        string relativeUri,
        string notFoundErrorCode,
        int notFoundStatusCode,
        string notFoundMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(relativeUri, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result<T>.Failure(notFoundErrorCode, notFoundMessage, notFoundStatusCode);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return ServiceUnavailable<T>();

            if (!response.IsSuccessStatusCode)
                return ServiceUnavailable<T>();

            T? dto = await response.Content
                .ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return dto is null ? ServiceUnavailable<T>() : Result<T>.Success(dto);
        }
        catch (BrokenCircuitException)
        {
            return ServiceUnavailable<T>();
        }
        catch (HttpRequestException)
        {
            return ServiceUnavailable<T>();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServiceUnavailable<T>();
        }
    }

    private static Result<T> ServiceUnavailable<T>()
        => Result<T>.Failure(
            CommonErrorCodes.ServiceUnavailable,
            $"Downstream service {DownstreamName} is unavailable. Please retry shortly.",
            (int)HttpStatusCode.ServiceUnavailable);
}
