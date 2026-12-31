# SDD-INFRA-001 — Shared Infrastructure Library

> Status: Implemented
> Last updated: 2026-12-31
> Owner: TBD
> Category: Infrastructure

## 1. Context & Scope

This spec defines the cross-cutting infrastructure provided by the `Warehouse.Infrastructure` shared library. Every Warehouse microservice references this project to gain a consistent middleware pipeline, authentication, authorization, resilience, caching, messaging, health checks, and common base types. The library is domain-agnostic and MUST NOT contain business logic.

**ISA-95 Conformance:** ISA-95 Part 2 -- cross-cutting infrastructure supporting all operations domains. This library is not specific to any single ISA-95 operations domain; it provides the foundational plumbing that all domain services consume.

**In scope:**

- Middleware pipeline ordering and registration (`UseWarehousePipeline`)
- Correlation ID propagation (inbound, outbound, logging context)
- Global exception handling with ProblemDetails responses
- Permission-based authorization (`RequirePermissionAttribute`, handler, policy provider)
- Base API controller (`BaseApiController`) with Result-to-ActionResult helpers
- Base entity service (`BaseEntityService<TContext>`) with map/save helpers
- Primary flag management utility (`PrimaryFlagHelper`)
- JWT Bearer authentication registration and configuration
- API versioning (URL-based, `/api/v{version}/`)
- Swagger/OpenAPI with JWT security definition
- Health check registration (SQL Server, Redis readiness probes, liveness endpoint)
- Redis distributed cache registration (`IDistributedCache`)
- MassTransit/RabbitMQ message bus registration
- Polly resilience for typed HttpClients (retry, circuit breaker, timeouts)
- Feature flag registration (`IFeatureManager`)
- OpenTelemetry distributed tracing registration
- Column filters of the list endpoints (`Warehouse.GenericFiltering`)
- `Result` and `Result<T>` outcome types (defined in `Warehouse.Common`, consumed heavily here)

**Out of scope:**

- Domain-specific services, controllers, or business logic (see domain specs)
- NLog configuration files (defined per service, not in this library)
- Rate limiting (configured on the Gateway, not in this library)
- Database seeding (implemented per service)
- EF Core DbContext definitions (defined per domain in `*.DBModel` projects)
- Specific cache key definitions and TTLs (defined by consuming services)

**Related specs:**

- `SDD-AUTH-001` -- Authentication and authorization (consumes JWT middleware, permission handler, correlation ID)
- `SDD-CUST-001` -- Customers and accounts (consumes base controller, base entity service, cache, messaging)
- `SDD-INV-001` through `SDD-INV-004` -- Inventory domain (consumes all infrastructure components)
- `SDD-PURCH-001` -- Procurement operations (consumes base controller, base entity service, messaging)
- `SDD-FULF-001` -- Fulfillment operations (consumes base controller, base entity service, messaging)

---

## 2. Behavior

### 2.1 Middleware Pipeline Order

The `UseWarehousePipeline(swaggerEndpointTitle)` extension method on `WebApplication` MUST configure the middleware pipeline in the following exact order:

1. `CorrelationIdMiddleware` -- MUST be first in the pipeline
2. `GlobalExceptionHandlerMiddleware` -- MUST be second in the pipeline
3. Swagger UI -- MUST only be enabled in Development environment
4. `UseAuthentication()` -- JWT Bearer validation
5. `UseAuthorization()` -- permission-based checks
6. `MapControllers()` -- controller endpoint routing
7. Health check endpoints:
   - `/health/live` -- liveness probe with `Predicate = _ => false` (always healthy, no dependency checks)
   - `/health/ready` -- readiness probe filtered to checks tagged `"ready"` (SQL Server, Redis)

**Edge cases:**

- If `UseWarehousePipeline` is called in a non-Development environment, Swagger UI MUST NOT be registered.
- The liveness endpoint MUST always return HTTP 200 regardless of downstream dependency health.

### 2.2 Correlation ID Middleware

`CorrelationIdMiddleware` MUST:

- Read the `X-Correlation-ID` header from the incoming request.
- If the header is not present, generate a new GUID in `"D"` format (lowercase with hyphens).
- Store the correlation ID in `HttpContext.Items["CorrelationId"]`.
- Push the correlation ID into the NLog scope context as the `CorrelationId` property via `NLog.ScopeContext.PushProperty`.
- Register a callback via `Response.OnStarting` to set the `X-Correlation-ID` response header.
- Dispose the NLog scope property after the request completes (in a `finally` block).

The header name constant MUST be `"X-Correlation-ID"` and the items key constant MUST be `"CorrelationId"`, both defined as `public const` fields on the middleware class.

**Edge cases:**

- If the incoming `X-Correlation-ID` header contains a value, the middleware MUST use that value verbatim (no re-generation).
- If an exception is thrown by downstream middleware, the NLog scope MUST still be disposed (guaranteed by the `finally` block).

### 2.2.1 Composite Correlation Accessor & Consumer-Side Propagation

> **Reflective — implements CHG-ENH-008.** Documents the composite accessor wired in 2026-05.

To extend correlation propagation into MassTransit consume scopes (where no `HttpContext` exists), the correlation infrastructure exposes two cooperating services and one open-generic consume filter:

- `IMutableCorrelationIdAccessor` (`MutableCorrelationIdAccessor`) — scoped property bag exposing a settable `CorrelationId`. Registered via `AddCorrelationId()` and again defensively inside `AddWarehouseMessageBus`.
- `CorrelationIdAccessor : ICorrelationIdAccessor` — composite reader. Returns the mutable accessor's value when non-null/non-whitespace, otherwise falls back to `HttpContext.Items[CorrelationIdMiddleware.ItemKey]`. No public-surface changes: every consumer of `ICorrelationIdAccessor` continues to see one value per scope.
- `InboundCorrelationFilter<T> : IFilter<ConsumeContext<T>>` — open-generic MassTransit consume filter wired centrally via `cfg.UseConsumeFilter(typeof(InboundCorrelationFilter<>), context)` inside `AddWarehouseMessageBus`. Before the consumer body runs, the filter inspects the inbound `context.Message`; when it implements `ICorrelatedEvent` and carries a non-null/non-whitespace `CorrelationId`, the filter copies that value onto the scoped `IMutableCorrelationIdAccessor`.

**Behavioral guarantees:**

- Inside any MassTransit consume scope, `ICorrelationIdAccessor.CorrelationId` MUST return the inbound message's correlation ID, so calls to `IPublishEndpoint.PublishWithCorrelationAsync(...)` made from inside the consumer or any service it transitively invokes MUST propagate that ID onto every downstream event.
- Inside an HTTP request, the mutable accessor is empty (no filter populated it) and the composite reader falls back to `HttpContext.Items`, preserving the pre-CHG-ENH-008 behavior exactly.
- When the inbound message does NOT implement `ICorrelatedEvent`, or its `CorrelationId` is null/empty/whitespace, the filter is a no-op — the existing HTTP fallback path is unchanged.
- The filter MUST NOT swallow exceptions thrown by the downstream consumer pipeline (`next.Send(context)`). Failures inside its own propagation logic (e.g. logger resolution) MUST be defensively caught so the filter never breaks an otherwise-valid consume.

Because the filter is registered centrally inside `AddWarehouseMessageBus`, it applies to every consumer in every service that uses the extension (Auth, Customers, EventLog, Fulfillment, Inventory, Production, Purchasing) — correlation now spans HTTP request -> outbound event publish -> consumer scope -> downstream event publish end-to-end.

### 2.3 Correlation ID Delegating Handler

`CorrelationIdDelegatingHandler` MUST:

- Read the correlation ID from `HttpContext.Items["CorrelationId"]` via `IHttpContextAccessor`.
- If a correlation ID is present, add it as the `X-Correlation-ID` header on the outbound `HttpRequestMessage` using `TryAddWithoutValidation`.
- If no correlation ID is present (e.g., background task without HTTP context), the handler MUST NOT add the header and MUST NOT throw.

DI registration: `AddCorrelationId()` MUST register `IHttpContextAccessor` and `CorrelationIdDelegatingHandler` as transient.

### 2.4 Global Exception Handler Middleware

`GlobalExceptionHandlerMiddleware` MUST:

- Wrap the entire downstream pipeline in a `try/catch`.
- On unhandled exception, log the error via `ILogger` using a structured message template containing `{Method}` and `{Path}`.
- Return HTTP 500 with content type `application/problem+json`.
- Return a ProblemDetails body with:
  - `type`: `"https://warehouse.local/errors/INTERNAL_ERROR"`
  - `title`: `"Internal Server Error"`
  - `status`: `500`
  - `detail`: `"An unexpected error occurred. Please try again later."` (generic in all environments)
  - `instance`: the request path
- Serialize ProblemDetails using `System.Text.Json` with `camelCase` naming policy.

**Edge cases:**

- If no exception occurs, the middleware MUST pass the request through without modification.
- The detail field MUST NOT include the exception message or stack trace in any environment (prevent information leakage).

### 2.5 Permission-Based Authorization

The authorization system consists of four classes:

**`RequirePermissionAttribute`** MUST:

- Extend `AuthorizeAttribute` with policy `"Permission:{permission}"`.
- Be applicable to classes and methods with `AllowMultiple = true`.
- Expose a `Permission` property containing the raw permission string.

**`PermissionRequirement`** MUST:

- Implement `IAuthorizationRequirement`.
- Hold the required permission string (e.g., `"customers:read"`).

**`PermissionPolicyProvider`** MUST:

- Implement `IAuthorizationPolicyProvider`.
- For policy names starting with `"Permission:"`, dynamically create a policy requiring an authenticated user with the extracted `PermissionRequirement`.
- For all other policy names, delegate to the `DefaultAuthorizationPolicyProvider`.

**`PermissionAuthorizationHandler`** MUST:

- Extend `AuthorizationHandler<PermissionRequirement>`.
- Extract all `"permission"` claims from the JWT.
- Succeed the requirement if any permission claim matches:
  - **Exact match**: claim value equals the required permission (e.g., `"customers:read"` == `"customers:read"`).
  - **Wildcard match**: claim value equals `"{resource}:all"` for the same resource (e.g., `"customers:all"` grants `"customers:read"`).
- If no match is found, the handler MUST NOT call `context.Fail()` -- it simply does not call `context.Succeed()`, allowing other handlers to evaluate.

DI registration: `AddWarehouseAuthentication(configuration)` MUST register `PermissionPolicyProvider` and `PermissionAuthorizationHandler` as singletons.

**Edge cases:**

- A user with zero permission claims MUST fail all permission checks.
- A wildcard permission on a different resource (e.g., `"inventory:all"`) MUST NOT satisfy a requirement for `"customers:read"`.

### 2.6 Base API Controller

`BaseApiController` MUST be an abstract class decorated with `[ApiController]` and extending `ControllerBase`. It provides:

**`ToActionResult(Result result)`** MUST:

- Return `NoContent()` (204) when `result.IsSuccess` is true.
- Return a ProblemDetails `ObjectResult` with the appropriate status code when the result is a failure.

**`ToActionResult<T>(Result<T> result)`** MUST:

- Return `Ok(result.Value)` (200) when `result.IsSuccess` is true.
- Return a ProblemDetails `ObjectResult` with the appropriate status code when the result is a failure.

**`ToCreatedResult<T>(Result<T> result, string routeName, Func<T, object> routeValues)`** MUST:

- Return `CreatedAtRoute` (201) with the route name, route values derived from the value, and the value body when the result is a success.
- Return a ProblemDetails `ObjectResult` with the appropriate status code when the result is a failure.

**`GetCurrentUserId()`** MUST:

- Extract the user ID from the `ClaimTypes.NameIdentifier` claim, falling back to the `"sub"` claim.
- Return `int` (parsed from the claim value).

The private `ToProblemResult` method MUST produce a ProblemDetails with:

- `type`: `"https://warehouse.local/errors/{errorCode}"`
- `title`: the error code
- `status`: the status code from the Result
- `detail`: the error message from the Result
- `instance`: the request path

**Edge cases:**

- `GetCurrentUserId()` called without an authenticated user (no `sub` claim) will throw -- callers MUST ensure authentication is enforced via `[Authorize]` or `[RequirePermission]`.

### 2.7 Base Entity Service

`BaseEntityService<TContext>` where `TContext : DbContext` MUST be an abstract class providing:

**Constructor** MUST accept `TContext context` and `IMapper mapper`, exposing them as `protected` properties `Context` and `Mapper`.

**`MapToResult<TEntity, TDto>(TEntity entity)`** MUST map the entity to a DTO and return `Result<TDto>.Success`.

**`MapListToResult<TEntity, TDto>(IEnumerable<TEntity>)`** MUST map the collection to `IReadOnlyList<TDto>` and return the success result.

**`SaveChangesAsync(CancellationToken)`** MUST delegate to `Context.SaveChangesAsync`.

All async methods MUST use `ConfigureAwait(false)`.

**Edge cases:**

- `MapListToResult` with an empty collection MUST return a success Result containing an empty list.

### 2.8 Primary Flag Helper

`PrimaryFlagHelper` MUST be a static class providing:

**`UnsetOthersAsync<TEntity>(DbSet<TEntity>, Expression<Func<TEntity, bool>> filter, int excludeId, Action<TEntity> clearFlag, CancellationToken)`** MUST:

- Query all entities matching the filter except the one with `excludeId`.
- Call `clearFlag` on each matched entity to clear the primary/default flag.
- The entity type MUST implement `IEntity`.

**`PromoteNextAsync<TEntity>(DbSet<TEntity>, Expression<Func<TEntity, bool>> filter, Expression<Func<TEntity, DateTime>> orderBy, Action<TEntity> setFlag, CancellationToken)`** MUST:

- Query the first entity matching the filter ordered by the `orderBy` expression.
- If an entity is found, call `setFlag` to promote it.
- If no entity is found, do nothing (no-op).

**Edge cases:**

- `UnsetOthersAsync` when no other entities match the filter MUST complete without error.
- `PromoteNextAsync` when the DbSet has no matching entities MUST complete without error and not call `setFlag`.

### 2.9 Health Checks

`AddWarehouseHealthChecks(configuration)` MUST:

- Register a SQL Server health check using `ConnectionStrings:WarehouseDb`, tagged `["ready"]`.

`AddWarehouseRedisCache(configuration)` MUST also add a Redis health check tagged `["ready"]`.

Health check endpoints (registered in `UseWarehousePipeline`):

- `/health/live` -- MUST return HTTP 200 with no dependency checks (Predicate always returns false).
- `/health/ready` -- MUST run all checks tagged `"ready"` and return HTTP 200 only if all pass.

**Edge cases:**

- If SQL Server is unreachable, `/health/ready` MUST return HTTP 503 while `/health/live` still returns HTTP 200.
- If Redis is unreachable, `/health/ready` MUST return HTTP 503 while `/health/live` still returns HTTP 200.

### 2.10 Distributed Cache (Redis)

`AddWarehouseRedisCache(configuration)` MUST:

- Read `ConnectionStrings:Redis` from configuration, defaulting to `"localhost:6379"` if not present.
- Register `StackExchangeRedisCache` as the `IDistributedCache` implementation with instance name prefix `"warehouse:"`.
- Register `DistributedCacheService<T>`, the shared helper for cached lists, as an open-generic singleton.
- Add a Redis readiness health check tagged `["ready"]`.

**Cache usage pattern** (enforced by consuming services, documented here as the contract):

- Cache key convention: `{service}:{entity}:all` (e.g., `auth:permissions:all`).
- A service MUST cache its lists only through `DistributedCacheService<T>`: `GetListAsync` on read, `SetListAsync` with the lifetime after a miss, `InvalidateAsync` after every create, update or delete.
- Transactional data (stock levels, movements) MUST NOT be cached.

**Edge cases:**

- If Redis is unavailable, the helper MUST log a warning and MUST NOT throw: a read counts as a miss, so the list comes from the database, and a save succeeds. An entry that could not be cleared stays until its lifetime ends.
- The instance name prefix `"warehouse:"` ensures key isolation if Redis is shared with other applications.

### 2.11 Event Messaging (MassTransit/RabbitMQ)

`AddWarehouseMessageBus(configuration, configureConsumers?)` MUST:

- Read `RabbitMQ:Host` (default: `"localhost"`), `RabbitMQ:Username` (default: `"warehouse"`), `RabbitMQ:Password` (default: `"warehouse"`) from configuration.
- Register MassTransit with RabbitMQ transport using the default virtual host `"/"`.
- Call `cfg.ConfigureEndpoints(context)` for automatic consumer endpoint registration.
- If `configureConsumers` is provided, invoke it to register consumer types.

**Consumer naming:** Consumer class names MUST be unique across all services on the broker. `ConfigureEndpoints` names each queue after the consumer class, so two services that share a class name share one queue, and each message reaches only one of them. A generic consumer gets one queue per message type, named after the message: `OperationsEventConsumer<AuthAuditLoggedEvent>` reads `AuthAuditLoggedEvent`.

**Event publishing pattern** (enforced by consuming services):

- Inject the scoped `IPublishEndpoint`, never `IBus`, and `ICorrelationIdAccessor` into services that publish domain events. `IBus` would go around the in-memory outbox of the consumers.
- Publish events after `SaveChangesAsync` succeeds.
- Publish only with `PublishWithCorrelationAsync`. It sets the correlation ID and MUST NOT throw: a failed publish is logged as a warning with the event type and the event's fields. Callers MUST NOT wrap it in `try/catch`. While RabbitMQ is unreachable, the publish waits and the request gets no answer; the event is dropped with the warning when the request is cancelled or the publish fails.
- Event contracts MUST be `sealed record` types with `required` properties, defined in `Warehouse.ServiceModel/Events/`.
- Event naming convention: `{Entity}{PastTenseVerb}Event` (e.g., `StockMovementRecordedEvent`).

**Testing:** Test projects MUST use `services.AddMassTransitTestHarness()` to replace the real RabbitMQ transport with an in-memory bus.

**Edge cases:**

- If RabbitMQ is unreachable at startup, MassTransit will retry connections in the background. The service MUST start and serve HTTP requests regardless.
- If `configureConsumers` is null, no consumers are registered (publish-only mode).

### 2.12 Resilience (Polly)

`AddWarehouseHttpClient<TClient, TImpl>(baseAddress, forwardBearerToken = false)` MUST:

- Register a typed `HttpClient` with the given base address.
- Attach `CorrelationIdDelegatingHandler` for correlation ID propagation to outbound requests.
- When `forwardBearerToken` is `true`, append `BearerTokenForwardingHandler` to the pipeline **before** the standard resilience handler so the caller's JWT is re-attached on every retry attempt. The handler is registered as `Transient` (idempotent via `TryAddTransient`) and `IHttpContextAccessor` is added implicitly. The default `false` preserves backwards compatibility for callers that do not need JWT forwarding.
- Configure the standard resilience handler with:
  - **Retry:** 3 maximum attempts, 500ms base delay, exponential backoff with jitter.
  - **Circuit breaker:** 30s sampling duration, 5 minimum throughput, 15s break duration.
  - **Attempt timeout:** 10 seconds per attempt.
  - **Total request timeout:** 30 seconds.
- The type constraints MUST require `TClient : class` and `TImplementation : class, TClient`.

**Bearer token forwarding (`BearerTokenForwardingHandler`):** Located at `src/Warehouse.Infrastructure/Authorization/BearerTokenForwardingHandler.cs`. Copies the inbound `Authorization` header onto the outbound request when the inbound request has one. Does NOT synthesize a token when there is no ambient `HttpContext` (background jobs, message consumers) — the outbound call goes anonymous, the downstream returns 401, and the typed-client implementation MUST map that to `SERVICE_UNAVAILABLE` (503) just like Polly exhaustion. Background jobs that need to call permission-protected endpoints MUST acquire a service-principal token through a separate, explicit code path.

**Edge cases:**

- If the circuit breaker is open, requests MUST fail immediately with a `BrokenCircuitException` without contacting the downstream service. Typed clients MUST catch this exception and translate it to `Result<T>.Failure(SERVICE_UNAVAILABLE, 503)`.
- A downstream `401 Unauthorized` (typically caused by the inbound request having no `Authorization` header) MUST also be translated to `SERVICE_UNAVAILABLE` (503) — from the caller's perspective, the validation could not be performed and is an infrastructure-class failure, not user input error.
- First consumers: Fulfillment.API (`ICustomerClient`, `IInventoryClient`) and Purchasing.API (`IInventoryClient`) per `CHG-ENH-007`. Auth.API's permission validator wires `BearerTokenForwardingHandler` directly via `AddWarehousePermissionValidation` (predates the opt-in flag).
- `IInventoryClient` surface (as of `SDD-PROD-001`): `GetWarehouseByIdAsync(int, CancellationToken)`, `GetProductByIdAsync(int, CancellationToken)`, `GetAvailableStockAsync(int warehouseId, int productId, CancellationToken)`, `GetBomByIdAsync(int, CancellationToken)`. The BOM lookup is consumed by Production.API to resolve a BOM by primary key when creating a manufacturing order.

### 2.13 Feature Flags

`AddWarehouseFeatureFlags()` MUST:

- Register `IFeatureManager` from the `FeatureManagement` configuration section.

Feature flag constants MUST be defined in `FeatureFlags.cs`.

- Feature flags MUST default to `false` if not present in configuration.
- New flags MUST be added as `public const string` fields in `FeatureFlags.cs` -- magic strings MUST NOT be used.
- Template config files MUST include explicit `true` or `false` for each flag.

**Edge cases:**

- If the `FeatureManagement` section is missing entirely, all flags evaluate to `false`.
- If a flag name is misspelled in code (not using the constant), the behavior defaults to `false` silently.

### 2.14 JWT Authentication

`AddWarehouseAuthentication(configuration)` MUST:

- Bind `JwtSettings` from the `"Jwt"` configuration section.
- Register JWT Bearer as the default authentication and challenge scheme.
- Configure `TokenValidationParameters` with:
  - `ValidateIssuer = true`
  - `ValidateAudience = true`
  - `ValidateLifetime = true`
  - `ValidateIssuerSigningKey = true`
  - `ValidIssuer` from `Jwt:Issuer`
  - `ValidAudience` from `Jwt:Audience`
  - `IssuerSigningKey` from `Jwt:SecretKey` (HMAC-SHA256 symmetric key)
  - `ClockSkew = TimeSpan.Zero` (no tolerance for token expiration)

**Edge cases:**

- If `Jwt:SecretKey` is null or missing, the service will fail to start (null reference on key construction).
- If the secret key is shorter than 256 bits (32 bytes), HMAC-SHA256 may still function but SHOULD be at least 32 characters for security.

### 2.15 API Versioning

`AddWarehouseApiVersioning()` MUST:

- Set default API version to `1.0`.
- Assume default version when unspecified (`AssumeDefaultVersionWhenUnspecified = true`).
- Report API versions in response headers (`ReportApiVersions = true`).
- Use `UrlSegmentApiVersionReader` for URL-based versioning (`/api/v{version}/`).
- Configure the API explorer with `GroupNameFormat = "'v'VVV"` and `SubstituteApiVersionInUrl = true`.

### 2.16 Swagger/OpenAPI

`AddWarehouseSwagger(title, description)` MUST:

- Register a Swagger document for version `"v1"` with the provided title and description.
- Add a JWT Bearer security definition named `"Bearer"` (HTTP scheme, bearer format JWT, in header).
- Add a global security requirement referencing the Bearer scheme on all endpoints.

Swagger UI MUST only be enabled in Development environment (enforced by `UseWarehousePipeline`).

### 2.17 OpenTelemetry Distributed Tracing

`AddWarehouseTracing(configuration, serviceName)` MUST:

- Read `OpenTelemetry:OtlpEndpoint` from configuration, defaulting to `"http://localhost:4317"`.
- Configure the resource with the given service name and version `"1.0.0"`.
- Enable auto-instrumentation for:
  - ASP.NET Core (with filter excluding `/health` paths)
  - HttpClient
  - SQL Client (with `SetDbStatementForText = true`)
- Export traces via OTLP to the configured endpoint.

**Edge cases:**

- If the OTLP endpoint is unreachable, trace export fails silently -- the service MUST continue operating normally.
- Health check requests (`/health/*`) MUST be filtered out from tracing to reduce noise.

### 2.18 Column Filters

`ApplyFilter(query, rawFilter)` applies the `filter` parameter of the list endpoints. The SPA builds it in `buildFilterString.ts`.

- Syntax: clauses `(path,operator,'value')` joined with `and`. A row MUST match every clause. An apostrophe inside a value is written `\'`.
- Operators: `cn` contains, `sw` starts with, `ew` ends with, `eq` equals, `nq` does not equal.
- `path` is a property of the entity, or of an entity it points to (`category.name`), in any letter case.
- The value MUST be searched exactly as typed. No text has a special meaning, not even `null`, `[a,b]` or double quotes. One exception: a text that ends like the start of a clause, for example `')and(name,cn,`, is split there when a filter on another column follows it, and the filter is usually refused as broken syntax.
- An enum column MUST be compared by the name of its code, ignoring case: `cn` with `re` matches `Receipt` and `CustomerReturn`.
- `nq` MUST also return the rows without a value.
- An empty filter MUST return every row.
- Broken syntax, an unknown path or operator, or a column that is neither text nor enum MUST throw `FilterException`, which the client gets as HTTP 500 (§2.4). Apart from the exception above, no screen sends such a filter.

---

## 3. Validation Rules

### 3.1 Configuration Validation

| # | Setting | Rule | Consequence |
|---|---|---|---|
| V1 | `Jwt:SecretKey` | Required. SHOULD be at least 32 characters. | App fails to start with null reference if missing. |
| V2 | `Jwt:Issuer` | Required. | App fails to start if missing. |
| V3 | `Jwt:Audience` | Required. | App fails to start if missing. |
| V4 | `ConnectionStrings:WarehouseDb` | Required for health checks. | SQL Server health check reports unhealthy. |
| V5 | `ConnectionStrings:Redis` | Optional. Defaults to `"localhost:6379"`. | Cache operations fail; services fall back to database. |
| V6 | `RabbitMQ:Host` | Optional. Defaults to `"localhost"`. | While the host is unreachable, a request that publishes an event gets no answer (§2.11, E6). |
| V7 | `RabbitMQ:Username` | Optional. Defaults to `"warehouse"`. | Connection fails if credentials are wrong. |
| V8 | `RabbitMQ:Password` | Optional. Defaults to `"warehouse"`. | Connection fails if credentials are wrong. |
| V9 | `OpenTelemetry:OtlpEndpoint` | Optional. Defaults to `"http://localhost:4317"`. | Traces not exported. |
| V10 | `FeatureManagement:*` | Optional section. Flags default to `false` if absent. | Feature-gated code paths are disabled. |

### 3.2 Type Constraints

| # | Rule | Error |
|---|---|---|
| V11 | `BaseEntityService<TContext>` requires `TContext : DbContext`. | Compile-time error. |
| V13 | `PrimaryFlagHelper` methods require `TEntity : class, IEntity`. | Compile-time error. |
| V14 | `AddWarehouseHttpClient<TClient, TImpl>` requires `TClient : class` and `TImplementation : class, TClient`. | Compile-time error. |
| V15 | Feature flag names MUST use constants from `FeatureFlags.cs`. | Misnamed flags silently default to `false`. |

---

## 4. Error Rules

| # | Condition | HTTP Status | Error Code | Message |
|---|---|---|---|---|
| E1 | Unhandled exception caught by `GlobalExceptionHandlerMiddleware` | 500 | `INTERNAL_ERROR` | An unexpected error occurred. Please try again later. |
| E2 | Missing or invalid JWT token | 401 | *(JWT Bearer default)* | *(Framework default challenge response)* |
| E3 | Valid JWT but insufficient permissions (`PermissionAuthorizationHandler` fails) | 403 | *(Framework default forbid response)* | *(Framework default forbid response)* |
| E5 | Redis unavailable | -- | -- | Falls back to database. No error exposed to client. |
| E6 | RabbitMQ unavailable during event publish | -- | -- | No answer while the publish waits. The event is dropped with a warning in the log when the request is cancelled or the publish fails. |
| E7 | OTLP endpoint unavailable | -- | -- | Traces not exported. No error exposed to client. |
| E8 | `Result` failure mapped by `BaseApiController.ToProblemResult` | *(from Result)* | *(from Result)* | ProblemDetails with type `https://warehouse.local/errors/{errorCode}` |

All error responses produced by `BaseApiController` and `GlobalExceptionHandlerMiddleware` MUST use ProblemDetails (RFC 7807) format with `application/problem+json` content type.

---

## 5. Configuration Keys

| Key | Used By | Default | Description |
|---|---|---|---|
| `Jwt:SecretKey` | `AddWarehouseAuthentication` | *(required)* | HMAC-SHA256 signing key |
| `Jwt:Issuer` | `AddWarehouseAuthentication` | *(required)* | JWT token issuer |
| `Jwt:Audience` | `AddWarehouseAuthentication` | *(required)* | JWT token audience |
| `Jwt:AccessTokenExpirationMinutes` | `JwtSettings` | `30` | Access token lifetime |
| `Jwt:RefreshTokenExpirationDays` | `JwtSettings` | `7` | Refresh token lifetime |
| `ConnectionStrings:WarehouseDb` | `AddWarehouseHealthChecks` | *(required)* | SQL Server connection string |
| `ConnectionStrings:Redis` | `AddWarehouseRedisCache` | `localhost:6379` | Redis connection string |
| `RabbitMQ:Host` | `AddWarehouseMessageBus` | `localhost` | RabbitMQ host |
| `RabbitMQ:Username` | `AddWarehouseMessageBus` | `warehouse` | RabbitMQ username |
| `RabbitMQ:Password` | `AddWarehouseMessageBus` | `warehouse` | RabbitMQ password |
| `OpenTelemetry:OtlpEndpoint` | `AddWarehouseTracing` | `http://localhost:4317` | Jaeger OTLP endpoint |

---

## 6. Versioning Notes

- **v1 -- Initial specification (2026-04-07)**
  - Documents all existing `Warehouse.Infrastructure` components as implemented
  - Covers middleware pipeline, correlation ID, global exception handler, permission authorization, base controller, base entity service, primary flag helper, health checks, Redis cache, MassTransit messaging, Polly resilience, feature flags, JWT authentication, API versioning, Swagger, and OpenTelemetry tracing
  - Status: Active (reflects already-implemented behavior)

- **v2 -- Unique consumer class names (2026-12-27)** (non-breaking)
  - Added the consumer naming rule to §2.11
  - Reason: Inventory and Quality both had a `ProductionOutputEventConsumer`, so they shared one queue and each production output reached either stock or inspection, never both. Quality's class is now `ProductionOutputInspectionConsumer`, on its own queue `ProductionOutputInspection`; Inventory keeps its class and queue

- **v3 -- Unused members removed (2026-12-27)** (non-breaking in this repo)
  - Removed `BaseEntityService.FindOrNotFoundAsync` (§2.7, V12, E4), `BaseApiController.GetIpAddress` and `HasPermissionAsync` (§2.6), and the flags `EnableDatabaseSeeding` and `EnableSeedDefaultAdmin` (§2.13, §5)
  - Reason: no service here uses them. The Auth service uses the last four, from its own copy of this library in the `auth-service` repo

- **v4 -- Plain code instead of patterns (2026-12-31)** (non-breaking in this repo)
  - §2.11 says how the queue of a generic consumer is named. Reason: EventLog now reads its seven queues with one generic consumer
  - Added §2.18, the column filters. Reason: the library is now only as large as the filters the SPA sends, a second navigation of the same type and an enum column answered 500, and some texts were read as commands
  - §2.11, V6 and E6: `PublishWithCorrelationAsync` catches and logs a failed publish itself. Reason: four services dropped failed events without a log line and skipped the event after them. This replaces the try/catch in each service from `CHG-ENH-006`, Groups C and E
  - §2.11, V6 and E6 also say what happens while RabbitMQ is unreachable. Reason: a test with an unreachable host showed that the publish waits instead of failing at once, as it did before this version
  - §2.10: services cache lists only through `DistributedCacheService<T>`. Reason: eight services had their own copy, and in four of them lists and saves answered 500 without Redis

---

## 7. Test Plan

### Unit Tests -- CorrelationIdMiddlewareTests

- `InvokeAsync_NoHeader_GeneratesNewGuid` [Unit]
- `InvokeAsync_ExistingHeader_UsesProvidedValue` [Unit]
- `InvokeAsync_SetsResponseHeader` [Unit]
- `InvokeAsync_StoresInHttpContextItems` [Unit]

### Unit Tests -- GlobalExceptionHandlerMiddlewareTests

- `InvokeAsync_NoException_PassesThrough` [Unit]
- `InvokeAsync_UnhandledException_Returns500` [Unit]
- `InvokeAsync_UnhandledException_ReturnsProblemDetails` [Unit]
- `InvokeAsync_SetsApplicationProblemJsonContentType` [Unit]

### Unit Tests -- PermissionAuthorizationHandlerTests

- `HandleAsync_ExactPermissionMatch_Succeeds` [Unit]
- `HandleAsync_WildcardPermission_Succeeds` [Unit]
- `HandleAsync_NoMatchingPermission_Fails` [Unit]
- `HandleAsync_NoPermissionClaims_Fails` [Unit]
- `HandleAsync_DifferentResourceWildcard_Fails` [Unit]

### Unit Tests -- BaseApiControllerTests

- `ToActionResult_SuccessResult_ReturnsNoContent` [Unit]
- `ToActionResult_FailureResult_ReturnsProblemDetails` [Unit]
- `ToActionResultT_SuccessResult_ReturnsOkWithValue` [Unit]
- `ToActionResultT_FailureResult_ReturnsProblemDetails` [Unit]
- `ToCreatedResult_SuccessResult_ReturnsCreatedAtRoute` [Unit]
- `ToCreatedResult_FailureResult_ReturnsProblemDetails` [Unit]
- `GetCurrentUserId_ValidSubClaim_ReturnsUserId` [Unit]
- `GetCurrentUserId_NoClaim_Throws` [Unit]

### Unit Tests -- BaseEntityServiceTests

- `MapToResult_ValidEntity_ReturnsSuccessWithDto` [Unit]
- `MapListToResult_EmptyCollection_ReturnsSuccessWithEmptyList` [Unit]
- `MapListToResult_MultipleEntities_ReturnsSuccessWithDtoList` [Unit]

### Unit Tests -- PrimaryFlagHelperTests

- `UnsetOthersAsync_ExistingPrimary_UnsetsAllExceptExcluded` [Unit]
- `UnsetOthersAsync_NoOtherEntities_CompletesWithoutError` [Unit]
- `PromoteNextAsync_OtherEntitiesExist_PromotesFirstByOrder` [Unit]
- `PromoteNextAsync_NoEntities_DoesNothing` [Unit]

### Unit Tests -- CorrelationIdDelegatingHandlerTests

- `SendAsync_CorrelationIdInContext_AddsHeaderToOutboundRequest` [Unit]
- `SendAsync_NoCorrelationId_DoesNotAddHeader` [Unit]

### Unit Tests -- CorrelatedPublishExtensionsTests

- `PublishWithCorrelationAsync_PublishFails_LogsWarningAndReturns` [Unit]
- `CustomerServiceTests.CreateAsync_PublishFails_SucceedsAndPublishesAuditEvent` [Unit] (in `Warehouse.Customers.API.Tests`)

### Unit Tests -- Cached lists without Redis

- `CustomerCategoryServiceTests.CacheUnavailable_ListAndCreateStillSucceed` [Unit] (in `Warehouse.Customers.API.Tests`)

### Unit Tests -- IQueryableExtensionsTests (in `Warehouse.Inventory.API.Tests`)

- `ApplyFilter_EachOperatorAndPath_ReturnsMatchingRows` [Unit]
- `ApplyFilter_SpecialCharacters_FindsTheTextAsTyped` [Unit]
- `ApplyFilter_SecondNavigationOfTheSameType_FiltersByThatNavigation` [Unit]
- `ApplyFilter_ReasonCode_MatchesTheCodeName` [Unit]
- `ApplyFilter_NotEqualsOnMissingLocation_KeepsRowsWithoutLocation` [Unit]
- `ApplyFilter_BrokenFilter_ThrowsFilterException` [Unit]

---

## Key Files

| File | Purpose |
|---|---|
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | All `Add*` DI registration extension methods |
| `src/Warehouse.Infrastructure/Extensions/WebApplicationExtensions.cs` | `UseWarehousePipeline` middleware pipeline |
| `src/Warehouse.Correlation/Middleware/CorrelationIdMiddleware.cs` | Inbound correlation ID handling (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Infrastructure/Middleware/GlobalExceptionHandlerMiddleware.cs` | Global exception-to-ProblemDetails handler |
| `src/Warehouse.Correlation/Http/CorrelationIdDelegatingHandler.cs` | Outbound correlation ID propagation (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Correlation/Extensions/CorrelationServiceCollectionExtensions.cs` | `AddCorrelationId()` DI registration (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Auth.AspNetCore/Authorization/RequirePermissionAttribute.cs` | Permission attribute for controllers (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Auth.AspNetCore/Authorization/PermissionRequirement.cs` | Authorization requirement value object (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Auth.AspNetCore/Authorization/PermissionPolicyProvider.cs` | Dynamic policy provider for permissions (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Auth.AspNetCore/Authorization/PermissionAuthorizationHandler.cs` | JWT permission claim evaluator (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Auth.AspNetCore/Extensions/AuthServiceCollectionExtensions.cs` | `AddWarehouseAuthentication` / `AddWarehousePermissionValidation` DI (extracted package, CHG-REFAC-015) |
| `src/Warehouse.Infrastructure/Controllers/BaseApiController.cs` | Abstract base controller with Result helpers |
| `src/Warehouse.Infrastructure/Services/BaseEntityService.cs` | Abstract base service with EF Core helpers |
| `src/Warehouse.Infrastructure/Services/PrimaryFlagHelper.cs` | Static utility for IsPrimary/IsDefault management |
| `src/Warehouse.Infrastructure/Caching/DistributedCacheService.cs` | Shared helper for cached lists, keeps working without Redis |
| `src/Warehouse.Infrastructure/Correlation/CorrelatedPublishExtensions.cs` | `PublishWithCorrelationAsync`, the only way to publish a domain event |
| `src/Warehouse.Infrastructure/Configuration/FeatureFlags.cs` | Feature flag name constants |
| `src/Warehouse.Auth.AspNetCore/Configuration/JwtSettings.cs` | Strongly-typed JWT configuration model (extracted package, CHG-REFAC-015) |
| `src/Warehouse.GenericFiltering/Extensions/IQueryableExtensions.cs` | `ApplyFilter`, the column filters of the list endpoints |
| `src/Warehouse.Common/Models/Result.cs` | Non-generic Result outcome type |
| `src/Warehouse.Common/Models/ResultT.cs` | Generic Result<T> outcome type |
| `src/Warehouse.Common/Interfaces/IEntity.cs` | Entity marker interface with int Id |
