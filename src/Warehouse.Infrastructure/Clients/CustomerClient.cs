using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Polly.CircuitBreaker;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.DTOs.Customers;

namespace Warehouse.Infrastructure.Clients;

/// <summary>
/// Default <see cref="ICustomerClient"/> implementation backed by a typed
/// <see cref="HttpClient"/> registered via <c>AddWarehouseHttpClient</c>. Polly retry/circuit
/// breaker/timeout policies and correlation ID + JWT forwarding are attached by the registration
/// extension; this class only translates HTTP outcomes into <see cref="Result{T}"/> values.
/// </summary>
public sealed class CustomerClient : ICustomerClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a new instance with the typed HTTP client injected by the framework.
    /// </summary>
    public CustomerClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<Result<CustomerDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync($"api/v1/customers/{id}", cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return Result<CustomerDetailDto>.Failure(
                    CustomerErrorCodes.CustomerNotFound,
                    $"Customer {id} not found.",
                    (int)HttpStatusCode.NotFound);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return ServiceUnavailable<CustomerDetailDto>("Customers");

            if (!response.IsSuccessStatusCode)
                return ServiceUnavailable<CustomerDetailDto>("Customers");

            CustomerDetailDto? dto = await response.Content
                .ReadFromJsonAsync<CustomerDetailDto>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return dto is null
                ? ServiceUnavailable<CustomerDetailDto>("Customers")
                : Result<CustomerDetailDto>.Success(dto);
        }
        catch (BrokenCircuitException)
        {
            return ServiceUnavailable<CustomerDetailDto>("Customers");
        }
        catch (HttpRequestException)
        {
            return ServiceUnavailable<CustomerDetailDto>("Customers");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServiceUnavailable<CustomerDetailDto>("Customers");
        }
    }

    private static Result<T> ServiceUnavailable<T>(string downstream)
        => Result<T>.Failure(
            CommonErrorCodes.ServiceUnavailable,
            $"Downstream service {downstream} is unavailable. Please retry shortly.",
            (int)HttpStatusCode.ServiceUnavailable);
}
