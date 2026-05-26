using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Polly.CircuitBreaker;
using Warehouse.Common.ErrorCodes;
using Warehouse.Common.Models;
using Warehouse.ServiceModel.Clients;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.Infrastructure.Clients;

/// <summary>
/// Default <see cref="IQualityClient"/> implementation backed by a typed
/// <see cref="HttpClient"/> registered via <c>AddWarehouseHttpClient</c>. Polly retry/circuit
/// breaker/timeout policies, correlation ID propagation, and JWT bearer forwarding are attached
/// by the registration extension; this class only translates HTTP outcomes into
/// <see cref="Result{T}"/> values. Per CHG-FEAT-009 §2.2.
/// </summary>
public sealed class QualityClient : IQualityClient
{
    private const string DownstreamName = "Quality";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    /// <summary>
    /// Initializes a new instance with the typed HTTP client injected by the framework.
    /// </summary>
    public QualityClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<Result<ActiveHoldsResponse>> GetActiveHoldsAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(
                    $"api/v1/quality-holds/active-check?warehouseId={warehouseId}&productId={productId}",
                    cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return ServiceUnavailable();

            if (!response.IsSuccessStatusCode)
                return ServiceUnavailable();

            ActiveHoldsResponse? dto = await response.Content
                .ReadFromJsonAsync<ActiveHoldsResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return dto is null
                ? ServiceUnavailable()
                : Result<ActiveHoldsResponse>.Success(dto);
        }
        catch (BrokenCircuitException)
        {
            return ServiceUnavailable();
        }
        catch (HttpRequestException)
        {
            return ServiceUnavailable();
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServiceUnavailable();
        }
    }

    /// <summary>
    /// Builds the canonical <c>SERVICE_UNAVAILABLE</c> failure result for Quality downstream
    /// outcomes (Polly-exhausted, 5xx, anonymous 401, or null body).
    /// </summary>
    private static Result<ActiveHoldsResponse> ServiceUnavailable()
        => Result<ActiveHoldsResponse>.Failure(
            CommonErrorCodes.ServiceUnavailable,
            $"Downstream service {DownstreamName} is unavailable. Please retry shortly.",
            (int)HttpStatusCode.ServiceUnavailable);
}
