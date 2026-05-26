using Warehouse.Common.Models;
using Warehouse.ServiceModel.Responses.Quality;

namespace Warehouse.ServiceModel.Clients;

/// <summary>
/// Typed HTTP client contract for cross-service quality hold lookups (Quality.API).
/// Implementations MUST be registered via
/// <c>AddWarehouseHttpClient&lt;IQualityClient, QualityClient&gt;(baseAddress, forwardBearerToken: true)</c>
/// so JWT propagation, correlation IDs, and Polly resilience are inherited from the shared extension.
/// See CHG-FEAT-009 §2.2 (third consumer of the typed-client pattern established by CHG-ENH-007).
/// </summary>
public interface IQualityClient
{
    /// <summary>
    /// Returns the set of active quality holds matching <paramref name="warehouseId"/> and
    /// <paramref name="productId"/> via <c>GET /api/v1/quality-holds/active-check</c> on
    /// Quality.API. Returns <see cref="Result{T}.Success"/> on HTTP 200 with the parsed
    /// <see cref="ActiveHoldsResponse"/> (an empty match is still 200 with
    /// <c>HasActiveHold = false</c>); returns <see cref="Result{T}.Failure"/> with
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures. Never throws
    /// on documented downstream outcomes. Per CHG-FEAT-009 §2.2 B9 / B12.
    /// </summary>
    Task<Result<ActiveHoldsResponse>> GetActiveHoldsAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken);
}
