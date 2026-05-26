# CHG-ENH-007 — Cross-Service Validation via Typed HttpClients

> Status: Draft
> Last updated: 2026-05-22
> Owner: TBD
> Priority: P1
> Version: v1.2

## 1. Context & Scope

**Why this change is needed:**

Six MUST rules in already-active domain specs (`SDD-FULF-001` §§2.1.1, 2.1.2, 2.2.1, 2.7.1 and `SDD-PURCH-001` §2.7.2) require Fulfillment and Purchasing to validate cross-context references (customer, warehouse, product, available stock) by calling Inventory and Customers over HTTP. These rules are currently **stubbed as `// TODO:` comments** at six call sites because the typed-HttpClient + Polly pattern documented in `SDD-INFRA-001` §2.12 has no consumers yet. The Microservices Plan ("Deferred Items → Cross-Service Validations" — `source/MICROSERVICES-PLAN.md` lines 725–738) calls this out as the first real use case for `AddWarehouseHttpClient<TClient, TImpl>(baseAddress)`.

This change spec does **not** introduce new business rules. The source-of-truth behavior already lives in the domain SDDs; this change documents and schedules the integration mechanics — wiring up the typed clients, replacing the TODOs with executable calls, and standardising the failure mapping (per-call 4xx + cross-cutting `SERVICE_UNAVAILABLE` when Polly is exhausted).

**Scope:**

- [x] Backend API changes (Fulfillment.API, Purchasing.API DI composition + service edits)
- [ ] Database schema changes
- [ ] Frontend changes
- [x] Configuration changes (new `Services:Inventory:BaseAddress` and `Services:Customers:BaseAddress` keys in two `appsettings.json.template` files)

**Out of scope:**

- New endpoints on Inventory.API or Customers.API — all six validations are satisfied by **existing** `GET /api/v1/{resource}/{id:int}` endpoints and the existing `GET /api/v1/stock-levels` search (see §7).
- Gateway routing changes (the inter-service calls are service-to-service, not through YARP).
- Changes to the database, EF Core models, AutoMapper profiles, or domain events.
- Changes to controller route templates or DTO shapes of Purchasing/Fulfillment endpoints — request and response contracts are unchanged.
- Integration tests against a stood-up Inventory/Customers instance. Integration tests for Fulfillment and Purchasing remain deferred (matches the existing pattern: 87 Purchasing + 85 Fulfillment integration tests already deferred per `MICROSERVICES-PLAN.md`).

**Related specs:**

- `SDD-INFRA-001` §2.12 — Resilience (Polly) and `AddWarehouseHttpClient<TClient, TImpl>` contract. The library extension is fully implemented; this change is its first consumer.
- `SDD-INFRA-001` §2.3 — Correlation ID outbound propagation via `CorrelationIdDelegatingHandler`, attached automatically by `AddWarehouseHttpClient`.
- `SDD-FULF-001` §§2.1.1, 2.1.2, 2.2.1, 2.7.1 — Fulfillment MUST rules being made executable.
- `SDD-PURCH-001` §2.7.2 — Purchasing MUST rule being made executable.
- `CHG-ENH-006` — Correlation ID propagation (the delegating handler this change relies on).
- `CHG-ENH-005` — Error code and ProblemDetails contract (every new error code constant introduced here follows that contract).

---

## 2. Behavior (RFC 2119)

### 2.1 Typed HttpClient Registration

- **B1.** Fulfillment.API MUST register two typed HttpClients during composition root setup: `IInventoryClient` (implementation `InventoryClient`) and `ICustomerClient` (implementation `CustomerClient`). Both MUST be registered via `services.AddWarehouseHttpClient<TClient, TImpl>(baseAddress)` from `Warehouse.Infrastructure` (`SDD-INFRA-001` §2.12). **Reflective update (CHG-FEAT-009):** Fulfillment.API also registers a third typed HttpClient `IQualityClient` (implementation `QualityClient`) using the same extension. The roster of typed clients in Fulfillment.API is therefore: `IInventoryClient`, `ICustomerClient`, `IQualityClient`.
- **B2.** Purchasing.API MUST register one typed HttpClient: `IInventoryClient` (implementation `InventoryClient`), via the same `AddWarehouseHttpClient<TClient, TImpl>` extension.
- **B3.** The base address for each client MUST be read from configuration:
  - `Services:Inventory:BaseAddress` — used by `IInventoryClient` in both Fulfillment.API and Purchasing.API.
  - `Services:Customers:BaseAddress` — used by `ICustomerClient` in Fulfillment.API.
  Both keys MUST be present in the matching service's `appsettings.json.template` (see §7).
- **B4.** Services MUST NOT bypass `AddWarehouseHttpClient` to instantiate raw `HttpClient` or to attach correlation/resilience policies manually. Polly retry/circuit-breaker/timeout configuration and `CorrelationIdDelegatingHandler` attachment are the responsibility of the shared extension (see `SDD-INFRA-001` §2.12 and §2.3).

### 2.2 Client Contract

- **B5.** Each client interface MUST live in `Warehouse.ServiceModel/Clients/` so that both consuming services can reference it without taking a dependency on the downstream service's API project. Implementations live in `Warehouse.Infrastructure/Clients/` because they take transport-layer dependencies (Polly's `BrokenCircuitException`, `Warehouse.Common.ErrorCodes`) that `Warehouse.ServiceModel` is intentionally free of.
- **B6.** Every client method MUST accept a `CancellationToken` and propagate it to `HttpClient.SendAsync` / `GetAsync`.
- **B7.** Every client method MUST return a `Result<T>` (success) or `Result.Failure(errorCode, message, statusCode)` (downstream failure). Clients MUST NOT throw on documented downstream failures (4xx/5xx after retries) — they translate them into `Result` failures so the calling service can route them through the standard `Result -> ToActionResult -> ProblemDetails` pipeline.
- **B8.** When the downstream call returns HTTP 200, the client MUST deserialize the JSON body and return `Result<T>.Success(value)`.
- **B9.** When the downstream call returns HTTP 404, the client MUST return `Result<T>.Failure` with the per-call error code listed in §3 (e.g., `CUSTOMER_NOT_FOUND`, `INVALID_WAREHOUSE`, `INVALID_PRODUCT`), preserving the 404 status.
- **B10.** When the downstream call surfaces a `BrokenCircuitException`, `HttpRequestException`, `TaskCanceledException` (Polly attempt-timeout or total-timeout per `SDD-INFRA-001` §2.12), or any other transient failure after Polly retries are exhausted, the client MUST return `Result<T>.Failure(SERVICE_UNAVAILABLE, ..., 503)`. The client MUST NOT silently swallow the failure and MUST NOT allow the calling service to proceed as if the validation succeeded.
- **B11.** For non-4xx, non-success responses (e.g., 500 from downstream that escapes Polly), the client MUST return `Result<T>.Failure(SERVICE_UNAVAILABLE, ..., 503)`. The downstream `traceId` / correlation ID, when present in the response, SHOULD be logged but MUST NOT be surfaced in the `detail` field returned to the end user.

### 2.3 TODO Replacement Sites

The following six TODOs MUST be replaced with real calls in the exact files cited. Each call is a synchronous validation gate — the calling method MUST short-circuit with the cited `Result.Failure` on validation failure and MUST NOT persist any entity changes (no partial creates).

| # | File (absolute path under repo) | Method | Line | Validation | Downstream Call | Failure Result |
|---|---|---|---|---|---|---|
| 1 | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/SalesOrderService.cs` | `CreateAsync` | 48 | Customer exists | `ICustomerClient.GetByIdAsync(request.CustomerId, ct)` | `CUSTOMER_NOT_FOUND` (404) |
| 1b | same | `CreateAsync` | 48 | Customer is active | same call, inspect `IsActive` on `CustomerDetailDto` | `CUSTOMER_INACTIVE` (409) |
| 2 | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/SalesOrderService.cs` | `CreateAsync` | 52 | Warehouse exists | `IInventoryClient.GetWarehouseByIdAsync(request.WarehouseId, ct)` | `INVALID_WAREHOUSE` (400) |
| 3 | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/SalesOrderService.cs` | `AddLineAsync` (no TODO yet — insert validation after the duplicate-product check at line 217 and before the price-resolver call at line 219) | 218 | Product exists | `IInventoryClient.GetProductByIdAsync(request.ProductId, ct)` | `INVALID_PRODUCT` (400) |
| 3b | same | `BuildResolvedLinesAsync` (inside `CreateAsync` path; `SalesOrderService.cs` line 102 loop, no existing TODO) | 102 | Product exists (per line) | same call, per `lineReq.ProductId` | `INVALID_PRODUCT` (400) |
| 4 | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/PickListService.cs` | `GenerateAsync` | 58 | Sufficient available stock per product across the SO's warehouse (sum across all locations within that warehouse — no `LocationId` filter) | `IInventoryClient.GetAvailableStockAsync(warehouseId, productId, ct)` | `INSUFFICIENT_STOCK` (409) |
| 5 | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/CustomerReturnService.cs` | `CreateAsync` | 52 | Customer exists | `ICustomerClient.GetByIdAsync(request.CustomerId, ct)` | `CUSTOMER_NOT_FOUND` (404) |
| 6 | `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/SupplierReturnService.cs` | `ConfirmAsync` | 109 | Sufficient stock per return line across the SR's warehouse (sum across all locations within that warehouse — no `LocationId` filter) | `IInventoryClient.GetAvailableStockAsync(warehouseId, productId, ct)` for each `SupplierReturnLine`; compare against requested quantity | `INSUFFICIENT_STOCK` (409) |

- **B12.** Each call site listed above MUST replace the existing TODO comment with the actual validation. If the client returns a failure, the service MUST return that failure to its controller unchanged (the controller's `ToActionResult` will surface ProblemDetails per `SDD-INFRA-001` §2.6).
- **B13.** For TODO #4 (pick list, `SDD-FULF-001` §2.2.1) and #6 (supplier return, `SDD-PURCH-001` §2.7.2), the service MUST evaluate stock availability **warehouse-wide** — i.e., the sum of `AvailableQuantity` across **all storage locations** within the SO's / SR's warehouse for a given `ProductId`. The check MUST NOT filter by `LocationId`, even when the inbound request/entity carries one (location pinning is reserved for the pick/reservation step, not the up-front availability gate). The check MUST fail with `INSUFFICIENT_STOCK` (409) when the warehouse-wide total available is less than the requested/demanded quantity for any product. The check MUST run BEFORE `Context.SaveChangesAsync` is invoked. The aggregation is performed server-side by Inventory.API (see §7.2) — the client method `IInventoryClient.GetAvailableStockAsync(warehouseId, productId, ct)` returns a single scalar total per `(warehouseId, productId)`.
- **B14.** Multiple per-line validations (TODOs #3b, #4, #6) MUST short-circuit on the first failing line. The error response MUST include `productId` and the requested vs available quantity (where applicable) in the ProblemDetails `extensions` object.

### 2.4 Resilience and Correlation

- **B15.** Outbound calls MUST inherit Polly retry (3 attempts, exponential backoff with jitter, 500ms base), circuit breaker (5 failures in 30s, 15s break), per-attempt timeout (10s), and total request timeout (30s) from `AddWarehouseHttpClient` (`SDD-INFRA-001` §2.12). The implementation MUST NOT redefine these policies.
- **B16.** The `X-Correlation-ID` header on outbound requests MUST be set by `CorrelationIdDelegatingHandler` (`SDD-INFRA-001` §2.3). Client code MUST NOT add the header manually and MUST NOT instantiate its own delegating handler.
- **B17.** When a circuit-breaker is open and a request is short-circuited (`BrokenCircuitException`), the client MUST treat the situation identically to "Polly exhausted" — return `SERVICE_UNAVAILABLE` (503). It MUST NOT retry or wait.

### 2.5 Authentication Propagation

- **B18.** Outbound calls MUST propagate the caller's JWT Bearer token by chaining `BearerTokenForwardingHandler` onto the typed HttpClient pipeline so the downstream `[RequirePermission]` checks evaluate under the caller's identity.
  - **Handler location (verified):** `src/Warehouse.Infrastructure/Authorization/BearerTokenForwardingHandler.cs`. The handler already lives in the shared `Warehouse.Infrastructure` library (introduced by `CHG-FIX-001` for the permission-fetch path) and is registered as `services.AddTransient<BearerTokenForwardingHandler>()` inside `AddWarehousePermissionValidation`. **No lifting is required** — both Fulfillment.API and Purchasing.API can reference it directly. Their `Program.cs` MUST add `services.AddTransient<BearerTokenForwardingHandler>()` before calling `AddWarehouseHttpClient<TClient,TImpl>` if `AddWarehousePermissionValidation` is not already on the pipeline.
  - **Registration:** Consumers in Fulfillment.API and Purchasing.API MUST register the handler on every typed HttpClient created via `AddWarehouseHttpClient<TClient,TImpl>` by calling `.AddHttpMessageHandler<BearerTokenForwardingHandler>()` on the returned `IHttpClientBuilder`. The handler is chained alongside `CorrelationIdDelegatingHandler` (already attached by the extension itself).
  - **Composition path (chosen):** Extend `AddWarehouseHttpClient<TClient,TImpl>` in `Warehouse.Infrastructure` to accept an optional `bool forwardBearerToken = false` flag and, when `true`, append `.AddHttpMessageHandler<BearerTokenForwardingHandler>()` to the builder *before* `AddStandardResilienceHandler` so the header is attached on every retry attempt. Fulfillment.API and Purchasing.API call `AddWarehouseHttpClient<IInventoryClient, InventoryClient>(baseAddress, forwardBearerToken: true)`. This keeps the existing call sites (Auth.API permission validator already wires the handler manually via `AddWarehousePermissionValidation`) untouched. The flag default is `false` to preserve backward compatibility.
  - **Absent inbound header:** If the inbound request has no `Authorization` header (e.g., an internal background job, scheduled hosted service, or message-bus consumer with no ambient `HttpContext`), `BearerTokenForwardingHandler` MUST NOT synthesize one — it short-circuits and lets the request go out anonymous. The downstream service will respond `401 Unauthorized`. In that case the client MUST map the failure to `Result<T>.Failure(CommonErrorCodes.ServiceUnavailable, "Downstream service is unavailable (no caller identity available for forwarding).", 503)` — i.e., the same `SERVICE_UNAVAILABLE` code as Polly exhaustion, because from the caller's perspective the validation could not be performed. A more specific code is intentionally **not** introduced: this is an infrastructure-class failure, not a user-facing input error, and it ought to be invisible during normal request-scoped operation. Background jobs that need to call these endpoints MUST acquire a service-principal token via a separate, explicit code path (out of scope for this change).
  - **Audit trail:** Because the JWT is forwarded verbatim, downstream audit logs (`auth.UserActionLogs`) attribute the read to the originating end user — preserving the audit chain.

### 2.6 Testing Constraints

- **B19.** Unit tests for the six TODO replacements MUST mock `IInventoryClient` / `ICustomerClient` interfaces. Tests MUST NOT spin up an actual Inventory.API or Customers.API instance, and MUST NOT depend on `WebApplicationFactory` for the downstream services.
- **B20.** A `BrokenCircuitException` / `HttpRequestException` thrown from the mock MUST be exercised by at least one test per service to verify the `SERVICE_UNAVAILABLE` fall-through (B10).

---

## 3. Validation Rules

| # | Field / Input | Rule | Error Code | HTTP |
|---|---|---|---|---|
| V1 | `CreateSalesOrderRequest.CustomerId` | Must resolve via `GET /api/v1/customers/{id}` to a 200 response | `CUSTOMER_NOT_FOUND` | 404 |
| V2 | `CreateSalesOrderRequest.CustomerId` | Resolved `CustomerDetailDto.IsActive` MUST be `true` | `CUSTOMER_INACTIVE` | 409 |
| V3 | `CreateSalesOrderRequest.WarehouseId` | Must resolve via `GET /api/v1/warehouses/{id}` to a 200 response | `INVALID_WAREHOUSE` | 400 |
| V4 | `CreateSalesOrderLineRequest.ProductId` (both `CreateAsync` and `AddLineAsync`) | Must resolve via `GET /api/v1/products/{id}` to a 200 response | `INVALID_PRODUCT` | 400 |
| V5 | Pick-list generation per product | `StockAvailabilityResponse.TotalAvailableQuantity` (warehouse-wide sum across all locations, server-aggregated) MUST be `>=` total demanded quantity for that product in the SO | `INSUFFICIENT_STOCK` | 409 |
| V6 | `CreateCustomerReturnRequest.CustomerId` | Must resolve via `GET /api/v1/customers/{id}` to a 200 response | `CUSTOMER_NOT_FOUND` | 404 |
| V7 | Supplier-return confirm per line | `StockAvailabilityResponse.TotalAvailableQuantity` (warehouse-wide sum across all locations, server-aggregated) MUST be `>=` line `Quantity` | `INSUFFICIENT_STOCK` | 409 |

Cross-field rule: All seven validations MUST run before `Context.SaveChangesAsync` and MUST short-circuit the operation (no partial entity creation).

---

## 4. Error Rules

| # | Condition | HTTP Status | Error Code (constant) | Message (developer English) |
|---|---|---|---|---|
| E1 | `ICustomerClient.GetByIdAsync` returns 404 | 404 | `CustomerErrorCodes.CustomerNotFound` (`"CUSTOMER_NOT_FOUND"`) — already exists | `"Customer {id} not found."` |
| E2 | `ICustomerClient.GetByIdAsync` returns 200 but `IsActive == false` | 409 | `CustomerErrorCodes.CustomerInactive` (`"CUSTOMER_INACTIVE"`) — **NEW constant** | `"Customer {id} is inactive."` |
| E3 | `IInventoryClient.GetWarehouseByIdAsync` returns 404 | 400 | `InventoryErrorCodes.InvalidWarehouse` (`"INVALID_WAREHOUSE"`) — already exists | `"Warehouse {id} does not exist."` |
| E4 | `IInventoryClient.GetProductByIdAsync` returns 404 | 400 | `InventoryErrorCodes.InvalidProduct` (`"INVALID_PRODUCT"`) — already exists | `"Product {id} does not exist."` |
| E5 | `IInventoryClient.GetAvailableStockAsync` returns `TotalAvailableQuantity` below requested | 409 | `CommonErrorCodes.InsufficientStock` (`"INSUFFICIENT_STOCK"`) — already exists | `"Insufficient stock for product {productId} at warehouse {warehouseId}: requested {requested}, available {available}."` |
| E6 | Any downstream call exhausts Polly (timeout, circuit open, transient 5xx, network exception) | 503 | `CommonErrorCodes.ServiceUnavailable` (`"SERVICE_UNAVAILABLE"`) — **NEW constant** | `"Downstream service {Inventory|Customers} is unavailable. Please retry shortly."` |

**ProblemDetails mapping (per `CHG-ENH-005`):**

- `type` = `"https://warehouse.local/errors/{ERROR_CODE}"`
- `title` = machine code (SCREAMING_SNAKE_CASE)
- `detail` = developer English from the message column
- `extensions` populated where applicable (`productId`, `warehouseId`, `customerId`, `requested`, `available`).

**Frontend i18n (`CHG-ENH-005` Group F):** Every NEW error code constant (`CUSTOMER_INACTIVE`, `SERVICE_UNAVAILABLE`) MUST have a matching `errors.CUSTOMER_INACTIVE` / `errors.SERVICE_UNAVAILABLE` entry added to BOTH `frontend/src/shared/i18n/locales/en.ts` and `frontend/src/shared/i18n/locales/bg.ts` in the SAME PR.

---

## 5. Versioning Notes

- **v1.0** — Initial change specification.
- **v1.1** — Resolved Q3 (JWT forwarding) and Q4 (warehouse-wide stock) before implementation. JWT-forwarding rule promoted from SHOULD to MUST; `AddWarehouseHttpClient` extension gains an opt-in `forwardBearerToken` flag that chains the existing `BearerTokenForwardingHandler` from `Warehouse.Infrastructure`. Stock-availability check is now warehouse-wide (no `LocationId` filter); the client method becomes `GetAvailableStockAsync(warehouseId, productId, ct)` and a new Inventory.API endpoint `GET /api/v1/stock-levels/availability` MUST be added as a sub-task within this change (see §7.2).
- **v1.2** — Spec drift cleanup post-validation: clarified client implementation location (§7.1), `AvailableQuantity` as computed expression (§7.2.1).

**API version impact:** No version bump.

The public surface of Purchasing and Fulfillment endpoints is unchanged — same routes, same request shapes, same response shapes. However, this is a **behavioural tightening**: requests that previously succeeded with bogus customer / warehouse / product IDs (because the validation was a `// TODO:` no-op) will now fail with the documented 4xx/409 errors. Existing clients that relied on the lax behavior MUST be updated to send valid IDs. The frontend already validates IDs through dropdowns sourced from Customers/Inventory, so end-user impact is expected to be limited to integration-test fixtures and any direct API consumers.

**Database migration required:** No.

**Configuration changes:** Yes. New configuration keys:

- `Services:Inventory:BaseAddress` — required in `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template` and `src/Interfaces/Purchasing/Warehouse.Purchasing.API/appsettings.json.template`.
- `Services:Customers:BaseAddress` — required in `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template`.

Both keys MUST be added to the `.template` files in the same PR per `CLAUDE.md` §0.1 "Configuration File Policy".

**Backwards compatibility:** Behavioural breaking — see "API version impact" above. Existing JSON contracts are fully compatible; runtime behaviour is stricter.

---

## 6. Test Plan

### Unit Tests

- [ ] `[Unit] SalesOrderService_CreateAsync_ReturnsCustomerNotFound_WhenCustomerClient404` — mock `ICustomerClient.GetByIdAsync` to return `Result.Failure("CUSTOMER_NOT_FOUND", ..., 404)`; assert `CreateAsync` returns that failure and no `SalesOrder` is persisted.
- [ ] `[Unit] SalesOrderService_CreateAsync_ReturnsCustomerInactive_WhenIsActiveFalse` — mock the customer client to return a `CustomerDetailDto` with `IsActive=false`; assert 409 `CUSTOMER_INACTIVE`.
- [ ] `[Unit] SalesOrderService_CreateAsync_ReturnsInvalidWarehouse_WhenInventoryClient404` — mock `IInventoryClient.GetWarehouseByIdAsync` to return 404; assert 400 `INVALID_WAREHOUSE`.
- [ ] `[Unit] SalesOrderService_CreateAsync_ReturnsInvalidProduct_WhenProductClient404` — mock product lookup to 404 for one of the lines in `BuildResolvedLinesAsync`; assert 400 `INVALID_PRODUCT` and that the SO is not persisted.
- [ ] `[Unit] SalesOrderService_AddLineAsync_ReturnsInvalidProduct_WhenProductClient404` — mock product lookup to 404; assert 400 `INVALID_PRODUCT` and that no `SalesOrderLine` is added.
- [ ] `[Unit] SalesOrderService_CreateAsync_ReturnsServiceUnavailable_WhenCustomerClientCircuitOpen` — mock client to return `Result.Failure("SERVICE_UNAVAILABLE", ..., 503)`; assert 503 propagation and no DB writes.
- [ ] `[Unit] PickListService_GenerateAsync_ReturnsInsufficientStock_WhenAvailableBelowDemand` — mock `IInventoryClient.GetAvailableStockAsync` to return `StockAvailabilityResponse.TotalAvailableQuantity` less than the warehouse-wide demand for at least one product; assert 409 `INSUFFICIENT_STOCK` and that no `PickList` is persisted and no `StockReservationRequestedEvent` is published.
- [ ] `[Unit] PickListService_GenerateAsync_IgnoresLocationIdFilter` — supply an SO whose lines carry `LocationId` values; assert `IInventoryClient.GetAvailableStockAsync` is called with only `(warehouseId, productId)` and never receives a `LocationId` argument (compile-time enforced via interface signature) — i.e., availability is evaluated warehouse-wide.
- [ ] `[Unit] PickListService_GenerateAsync_ReturnsServiceUnavailable_WhenInventoryClientCircuitOpen` — assert 503 `SERVICE_UNAVAILABLE` propagation.
- [ ] `[Unit] CustomerReturnService_CreateAsync_ReturnsCustomerNotFound_WhenCustomerClient404` — assert 404 `CUSTOMER_NOT_FOUND` and that no `CustomerReturn` is persisted.
- [ ] `[Unit] SupplierReturnService_ConfirmAsync_ReturnsInsufficientStock_PerLine` — supply two return lines; mock `IInventoryClient.GetAvailableStockAsync` to return `TotalAvailableQuantity` sufficient for line 1 and insufficient for line 2; assert 409 `INSUFFICIENT_STOCK`, that no `SupplierReturnCompletedEvent` is published, and that the `SupplierReturn.Status` remains `Draft`.
- [ ] `[Unit] SupplierReturnService_ConfirmAsync_ReturnsServiceUnavailable_WhenInventoryClientCircuitOpen` — assert 503 fall-through and no event published.

### Client-Level Unit Tests (`Warehouse.ServiceModel.Clients`)

- [ ] `[Unit] CustomerClient_GetByIdAsync_Maps200ToSuccess` — `HttpClient` mocked via `DelegatingHandler` to return 200 + body; assert deserialization.
- [ ] `[Unit] CustomerClient_GetByIdAsync_Maps404ToCustomerNotFound` — assert `Result.Failure` with `CUSTOMER_NOT_FOUND`, 404.
- [ ] `[Unit] InventoryClient_GetWarehouseByIdAsync_Maps404ToInvalidWarehouse` — assert `INVALID_WAREHOUSE`, 400.
- [ ] `[Unit] InventoryClient_GetProductByIdAsync_Maps404ToInvalidProduct` — assert `INVALID_PRODUCT`, 400.
- [ ] `[Unit] InventoryClient_GetAvailableStockAsync_Returns200WithScalarTotal` — mock `200 OK` body `{ warehouseId, productId, totalAvailableQuantity }` and assert deserialization preserves the scalar.
- [ ] `[Unit] InventoryClient_GetAvailableStockAsync_Returns200WithZero_WhenNoStockRecords` — assert that a `200` response with `totalAvailableQuantity = 0` is surfaced as success (not as `NOT_FOUND`), so the caller can compare `0 < demand` and emit `INSUFFICIENT_STOCK` itself.
- [ ] `[Unit] HttpClients_BrokenCircuitException_MappedToServiceUnavailable` — assert 503 `SERVICE_UNAVAILABLE`.
- [ ] `[Unit] HttpClients_HttpRequestException_MappedToServiceUnavailable` — same.
- [ ] `[Unit] HttpClients_Downstream401_MappedToServiceUnavailable` — when the downstream returns 401 (e.g., inbound request had no `Authorization` header so the forwarding handler sent the outbound call anonymous), assert the client returns `SERVICE_UNAVAILABLE` (503), per B18.
- [ ] `[Unit] AddWarehouseHttpClient_ChainsBearerTokenHandler_WhenForwardBearerTokenTrue` — register a typed client with `forwardBearerToken: true`; resolve the `HttpMessageHandler` chain; assert `BearerTokenForwardingHandler` is present in the pipeline between `CorrelationIdDelegatingHandler` and the resilience handler.
- [ ] `[Unit] AddWarehouseHttpClient_DoesNotChainBearerTokenHandler_WhenForwardBearerTokenFalse` — default registration MUST NOT include `BearerTokenForwardingHandler` (back-compat).

### Integration Tests

- [ ] **Deferred.** Integration tests against a stood-up Inventory.API / Customers.API are out of scope for this change (consistent with the 87 Purchasing + 85 Fulfillment integration tests already deferred per `MICROSERVICES-PLAN.md` "Deferred Items"). When the integration test base lands, add: `[Integration] SalesOrderController_Create_AgainstRealCustomersApi_Returns404ForUnknownCustomer` and equivalents for each TODO site.

---

## 7. Detailed Design

### 7.1 Client Interfaces (sketch)

Interfaces live in `src/Warehouse.ServiceModel/Clients/` (callers throughout the solution depend only on the interface). Implementations live in `src/Warehouse.Infrastructure/Clients/` because they take transport-layer dependencies (Polly's `BrokenCircuitException`, `Warehouse.Common.ErrorCodes`) that `Warehouse.ServiceModel` is intentionally free of.

```csharp
// src/Warehouse.ServiceModel/Clients/ICustomerClient.cs
namespace Warehouse.ServiceModel.Clients;

public interface ICustomerClient
{
    Task<Result<CustomerDetailDto>> GetByIdAsync(int id, CancellationToken cancellationToken);
}

// src/Warehouse.ServiceModel/Clients/IInventoryClient.cs
namespace Warehouse.ServiceModel.Clients;

public interface IInventoryClient
{
    Task<Result<WarehouseDetailDto>> GetWarehouseByIdAsync(int id, CancellationToken cancellationToken);

    Task<Result<ProductDetailDto>> GetProductByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the warehouse-wide total available quantity for a product, aggregated across all
    /// storage locations within the warehouse. No location filter is applied — location pinning
    /// belongs to the reservation/pick step, not the availability gate.
    /// </summary>
    Task<Result<StockAvailabilityResponse>> GetAvailableStockAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken);
}

// src/Warehouse.ServiceModel/DTOs/Inventory/StockAvailabilityResponse.cs
public sealed record StockAvailabilityResponse
{
    public required int WarehouseId { get; init; }
    public required int ProductId { get; init; }
    public required decimal TotalAvailableQuantity { get; init; }
}
```

Implementations (`CustomerClient`, `InventoryClient`) MUST:

- Accept `HttpClient` via constructor (`IHttpClientFactory` resolves it through `AddWarehouseHttpClient`).
- Call `GetAsync($"api/v1/customers/{id}")` / `GetAsync($"api/v1/warehouses/{id}")` / `GetAsync($"api/v1/products/{id}")` / `GetAsync($"api/v1/stock-levels/availability?warehouseId={warehouseId}&productId={productId}")`.
- Branch on `response.StatusCode`:
  - `200` → deserialize via `System.Text.Json` (camelCase) and return `Result<T>.Success`.
  - `404` → return the per-call `Result.Failure` from §4 E1/E3/E4. (The availability endpoint MUST return `200` with `TotalAvailableQuantity = 0` rather than `404` when the `(warehouseId, productId)` pair has no stock records — a missing row is "zero available", not "not found".)
  - `401` (caller token rejected by downstream) → return `Result<T>.Failure(CommonErrorCodes.ServiceUnavailable, ..., 503)` per B18.
  - anything else, or any exception → `Result<T>.Failure("SERVICE_UNAVAILABLE", ..., 503)`.

### 7.2 Downstream Endpoints Used (verified against existing controllers)

| Client method | Downstream route | Controller (file) | Route name |
|---|---|---|---|
| `ICustomerClient.GetByIdAsync` | `GET /api/v1/customers/{id:int}` | `src/Interfaces/Customers/Warehouse.Customers.API/Controllers/CustomersController.cs` line 86 | `GetCustomerById` |
| `IInventoryClient.GetWarehouseByIdAsync` | `GET /api/v1/warehouses/{id:int}` | `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/WarehousesController.cs` line 73 | `GetWarehouseById` |
| `IInventoryClient.GetProductByIdAsync` | `GET /api/v1/products/{id:int}` | `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductsController.cs` line 72 | `GetProductById` |
| `IInventoryClient.GetAvailableStockAsync` | `GET /api/v1/stock-levels/availability?warehouseId={w}&productId={p}` | `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StockLevelsController.cs` (**NEW endpoint — see §7.2.1**) | `GetAvailableStock` |

Three of the four endpoints already exist and require `[RequirePermission(...)]`. The fourth (`GET /api/v1/stock-levels/availability`) MUST be added in this change as a sub-task. JWT propagation onto outbound calls is mandatory per B18 (`BearerTokenForwardingHandler` chained via the new `forwardBearerToken: true` flag on `AddWarehouseHttpClient`).

#### 7.2.1 New Inventory.API Endpoint (sub-task — NOT a separate spec)

A new endpoint MUST be added to `StockLevelsController` to serve the warehouse-wide availability lookup. Adding it is in-scope for this CHG; it does NOT need its own SDD because it is a thin aggregation read modelled on the existing `GetSummaryByProductAsync`.

- **Route:** `GET /api/v1/stock-levels/availability?warehouseId={int}&productId={int}`
- **Method name:** `GetAvailableStockAsync`
- **Route name:** `GetAvailableStock`
- **Permission:** `[RequirePermission("stock-levels:read")]` (re-use the existing permission — no new RBAC scope is introduced).
- **Request:** Two `[FromQuery]` `int` parameters, both required and `> 0`. FluentValidation MUST enforce these and emit `INVALID_WAREHOUSE` / `INVALID_PRODUCT` codes for malformed input.
- **Response:** `200 OK` with `StockAvailabilityResponse { warehouseId, productId, totalAvailableQuantity }`. The handler MUST sum `AvailableQuantity` (computed as `QuantityOnHand - QuantityReserved`) across **all** `StockLevel` rows where `WarehouseId == warehouseId AND ProductId == productId` (no `LocationId` filter). The empty-result case returns `200 OK` with `TotalAvailableQuantity = 0` — never `404`.
- **Caching:** This endpoint MUST NOT be cached (per `CLAUDE.md` §0.3 A "Caching" — stock levels are transactional data).
- **`[ProducesResponseType]`:** `StockAvailabilityResponse` (200), `ProblemDetails` (400) for invalid query, `ProblemDetails` (401/403) for auth.
- **Service layer:** Add `Task<Result<StockAvailabilityResponse>> GetAvailableAsync(int warehouseId, int productId, CancellationToken ct)` to `IStockLevelService`. Implementation aggregates via EF Core: `_db.StockLevels.Where(...).SumAsync(s => s.AvailableQuantity, ct)`.

### 7.3 Error Code Constant Additions

Audited against the existing `Warehouse.Common/ErrorCodes/*.cs` files:

| Code | File | Status |
|---|---|---|
| `CUSTOMER_NOT_FOUND` | `CustomerErrorCodes.cs` line 9 | Already exists |
| `CUSTOMER_INACTIVE` | `CustomerErrorCodes.cs` | **NEW — must be added.** Suggested constant: `public const string CustomerInactive = "CUSTOMER_INACTIVE";` |
| `INVALID_WAREHOUSE` | `InventoryErrorCodes.cs` line 36 | Already exists |
| `INVALID_PRODUCT` | `InventoryErrorCodes.cs` line 18 | Already exists |
| `INSUFFICIENT_STOCK` | `CommonErrorCodes.cs` line 21 | Already exists |
| `SERVICE_UNAVAILABLE` | `CommonErrorCodes.cs` | **NEW — must be added.** Suggested constant: `public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";` |

### 7.4 DI Composition

The `AddWarehouseHttpClient<TClient,TImpl>` extension in `Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` MUST be extended with an optional `forwardBearerToken` parameter:

```csharp
public static IServiceCollection AddWarehouseHttpClient<TClient, TImplementation>(
    this IServiceCollection services,
    string baseAddress,
    bool forwardBearerToken = false)
    where TClient : class
    where TImplementation : class, TClient
{
    if (forwardBearerToken)
        services.TryAddTransient<BearerTokenForwardingHandler>();

    IHttpClientBuilder builder = services.AddHttpClient<TClient, TImplementation>(client =>
        {
            client.BaseAddress = new Uri(baseAddress);
        })
        .AddHttpMessageHandler<CorrelationIdDelegatingHandler>();

    if (forwardBearerToken)
        builder = builder.AddHttpMessageHandler<BearerTokenForwardingHandler>();

    builder.AddStandardResilienceHandler(options => { /* unchanged — see SDD-INFRA-001 §2.12 */ });

    return services;
}
```

Default `false` preserves backward compatibility for any future internal-network-only HttpClient that explicitly does NOT want to forward the caller's token.

In `Program.cs` for both Fulfillment.API and Purchasing.API (note `forwardBearerToken: true` on every registration — all four endpoints called are `[RequirePermission]`-protected):

```csharp
// Fulfillment.API
builder.Services.AddWarehouseHttpClient<IInventoryClient, InventoryClient>(
    builder.Configuration["Services:Inventory:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Inventory:BaseAddress not configured."),
    forwardBearerToken: true);

builder.Services.AddWarehouseHttpClient<ICustomerClient, CustomerClient>(
    builder.Configuration["Services:Customers:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Customers:BaseAddress not configured."),
    forwardBearerToken: true);

// Purchasing.API
builder.Services.AddWarehouseHttpClient<IInventoryClient, InventoryClient>(
    builder.Configuration["Services:Inventory:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Inventory:BaseAddress not configured."),
    forwardBearerToken: true);
```

### 7.5 Configuration Template Additions

`src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template` — add:

```json
"Services": {
  "Inventory": { "BaseAddress": "http://localhost:5003" },
  "Customers": { "BaseAddress": "http://localhost:5002" }
}
```

`src/Interfaces/Purchasing/Warehouse.Purchasing.API/appsettings.json.template` — add:

```json
"Services": {
  "Inventory": { "BaseAddress": "http://localhost:5003" }
}
```

Ports match `.claude/context/config.md` (Customers = 5002, Inventory = 5003). Docker-Compose overrides will substitute the service DNS names (`http://customers-api`, `http://inventory-api`) in the real `appsettings.json` per environment.

### 7.6 Service Layer Changes (call-site sketches)

`SalesOrderService.CreateAsync` (replacing lines 48–54):

```csharp
Result<CustomerDetailDto> customerResult = await _customerClient
    .GetByIdAsync(request.CustomerId, cancellationToken).ConfigureAwait(false);
if (!customerResult.IsSuccess)
    return Result<SalesOrderDetailDto>.Failure(customerResult.ErrorCode!, customerResult.ErrorMessage!, customerResult.StatusCode!.Value);
if (!customerResult.Value!.IsActive)
    return Result<SalesOrderDetailDto>.Failure(CustomerErrorCodes.CustomerInactive, $"Customer {request.CustomerId} is inactive.", 409);

Result<WarehouseDetailDto> warehouseResult = await _inventoryClient
    .GetWarehouseByIdAsync(request.WarehouseId, cancellationToken).ConfigureAwait(false);
if (!warehouseResult.IsSuccess)
    return Result<SalesOrderDetailDto>.Failure(InventoryErrorCodes.InvalidWarehouse, $"Warehouse {request.WarehouseId} does not exist.", 400);
```

Equivalent shape applies to TODOs #3, #3b, #4, #5, #6. Each replacement keeps the method under the 50-line limit and preserves the existing `Result<T>` propagation pattern (`csharp-base.md`).

### 7.7 Affected System Specs

| Spec ID | Status after this change | Notes |
|---|---|---|
| `SDD-FULF-001` | Reflective — no spec text change required, but the four MUST rules (§§2.1.1, 2.1.2, 2.2.1, 2.7.1) become executable. The next validator run should re-check that the implementation now satisfies them. |
| `SDD-PURCH-001` | Reflective — §2.7.2 becomes executable. |
| `SDD-INFRA-001` | Reflective — §2.12 now has its first consumers. The "Currently no consumers exist" sentence in 2.12 Edge cases SHOULD be updated to reference this change spec once shipped. |
| `SDD-INFRA-001` | **Authoritative addendum** — §2.12 `AddWarehouseHttpClient<TClient,TImpl>` gains the optional `bool forwardBearerToken = false` parameter that, when `true`, chains `BearerTokenForwardingHandler` onto the typed-client pipeline before the standard resilience handler. SDD-INFRA-001 §2.12 MUST be updated in the same PR to reflect the new signature and behaviour. |
| `SDD-INFRA-001` | New error code `SERVICE_UNAVAILABLE` is documented here; no infrastructure spec edit is required because the constant lives in `Warehouse.Common`. |
| `SDD-INVENTORY-001` (or the inventory stock-levels spec, whichever owns `StockLevelsController`) | **Authoritative addition** — a new endpoint `GET /api/v1/stock-levels/availability` is added (see §7.2.1). The owning system spec MUST be updated in the same PR to document the route, request, response, permission, and zero-row-as-zero-availability semantics. |

---

## Migration Plan

1. **Pre-deployment:** Provision real `Services:Inventory:BaseAddress` and `Services:Customers:BaseAddress` values in each environment's secret store / config map. Verify both downstream services are reachable from the Fulfillment and Purchasing pods/containers (internal DNS or service mesh). Pre-stage the new `appsettings.json.template` keys and the two new error-code constants (`CUSTOMER_INACTIVE`, `SERVICE_UNAVAILABLE`).
2. **Deployment:** Ship Fulfillment.API and Purchasing.API together (single deploy unit). Frontend i18n entries (`errors.CUSTOMER_INACTIVE`, `errors.SERVICE_UNAVAILABLE`) ship in the same PR.
3. **Post-deployment:** Monitor 4xx/409/503 rates on `POST /api/v1/sales-orders`, `POST /api/v1/pick-lists`, `POST /api/v1/customer-returns`, and `POST /api/v1/supplier-returns/{id}/confirm` for 48h. Expect a small increase in 400/404/409 responses (previously bogus IDs now caught) and near-zero 503s under normal operation.
4. **Rollback:** Revert the two API services to the previous image. The TODOs return; behaviour relaxes to the previous lax validation. No database state to undo. Frontend i18n entries can stay (they are harmless if the codes are never emitted).

---

## Open Questions

- [ ] **Q1.** Does the Customers.API expose a cheaper "exists + active" probe than the full `GET /api/v1/customers/{id}` payload? **Answer from codebase audit:** No — there is no `/exists` endpoint. `CustomersController.GetCustomerByIdAsync` (line 86) is the only single-customer GET, returning `CustomerDetailDto`. Using the full payload is acceptable for v1 because `IsActive` is on the DTO (`CustomerDetailDto.cs` line 41). If hot-path latency becomes a concern, a follow-up CHG can introduce a slim `GET /api/v1/customers/{id}/probe` endpoint returning `{ id, isActive }`.
- [ ] **Q2.** Does Inventory.API expose a cheap exists endpoint for products and warehouses? **Answer from codebase audit:** No — `WarehousesController.GetWarehouseByIdAsync` (line 73) and `ProductsController.GetProductByIdAsync` (line 72) return the full detail DTOs. Same conclusion as Q1 — acceptable for v1, slim probe endpoints can come later if profiling justifies.
- [x] **Q5.** ~~Should `IInventoryClient.SearchStockLevelsAsync` paginate?~~ **Resolved as a consequence of Q4:** the search/pagination concern goes away — the new `GetAvailableStockAsync` calls a dedicated `GET /api/v1/stock-levels/availability` aggregation endpoint that returns a single scalar total. No pagination, no `pageSize` argument.
