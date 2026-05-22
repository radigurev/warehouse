using Warehouse.Common.Models;
using Warehouse.ServiceModel.DTOs.Customers;

namespace Warehouse.ServiceModel.Clients;

/// <summary>
/// Typed HTTP client contract for cross-service customer lookups (Customers.API).
/// Implementations MUST be registered via
/// <c>AddWarehouseHttpClient&lt;ICustomerClient, CustomerClient&gt;(baseAddress, forwardBearerToken: true)</c>
/// so JWT propagation, correlation IDs, and Polly resilience are inherited from the shared extension.
/// See CHG-ENH-007 §7.1.
/// </summary>
public interface ICustomerClient
{
    /// <summary>
    /// Resolves a customer by identifier via <c>GET /api/v1/customers/{id}</c> on Customers.API.
    /// Returns <see cref="Result{T}.Success"/> on HTTP 200 with the parsed <see cref="CustomerDetailDto"/>;
    /// returns <see cref="Result{T}.Failure"/> with <c>CUSTOMER_NOT_FOUND</c> on 404 and
    /// <c>SERVICE_UNAVAILABLE</c> on transient/auth/Polly-exhausted failures. Never throws on
    /// documented downstream outcomes.
    /// </summary>
    Task<Result<CustomerDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken);
}
