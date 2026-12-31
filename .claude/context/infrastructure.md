# Infrastructure (Phase 1.5 — Implemented) & Mandatory Rules

> Loaded on demand. CLAUDE.md §0.3 already lists the always-enforced rules for caching, MassTransit, correlation IDs, etc.
> Open this file when: registering new services, choosing what to cache, adding a new event, configuring health checks, or working on the Gateway.

All Phase 1.5 infrastructure is implemented and active. Docker Compose manages all infrastructure containers via `docker-compose.infrastructure.yml`.

| # | Concern | Technology | Status | Mandatory Rules |
|---|---|---|---|---|
| 1 | **API Gateway** | YARP 2.3.0 | Done | All frontend traffic routes through port 5000 |
| 2 | **Health Checks** | AspNetCore.Diagnostics.HealthChecks | Done | Every service: `/health/live` + `/health/ready` |
| 3 | **Correlation IDs** | Custom middleware (`Warehouse.Infrastructure`) | Done | Auto-generated `X-Correlation-ID` on every request |
| 4 | **Centralized Logging** | NLog → Loki + Grafana | Done | All services push to Loki; Grafana at `localhost:3001` |
| 5 | **Distributed Tracing** | OpenTelemetry → Jaeger | Done | Auto-instrumentation on ASP.NET Core, HttpClient, SQL; Jaeger at `localhost:16686` |
| 6 | **Resilience (Polly)** | Microsoft.Extensions.Http.Resilience 9.x | Done | `AddWarehouseHttpClient<T,TImpl>()` — `IInventoryClient` / `ICustomerClient` / `IQualityClient` registered across Purchasing/Fulfillment/Production/Quality per CHG-ENH-007 + CHG-FEAT-009 |
| 7 | **Distributed Cache** | Redis 7.4 (StackExchange.Redis) | Active | `IDistributedCache` registered in Auth, Customers, Inventory, Purchasing, Fulfillment, Production, Quality. Cache lookup data only. |
| 8 | **Message Broker** | RabbitMQ 4.1 (MassTransit 8.x) | Active | `IPublishEndpoint` registered in all domain services. 20+ events. `InboundCorrelationFilter<T>` (CHG-ENH-008) propagates inbound CorrelationId to downstream publishes from consumer scopes. |
| 9 | **Rate Limiting** | ASP.NET Core RateLimiting | Done | Global per-IP limiter on Gateway (200 req/min) |
| 10 | **Feature Flags** | Microsoft.FeatureManagement 4.x | Active | `IFeatureManager` registered in Auth + Nomenclature. Gates database seeding. |
| 11 | **API Documentation** | Swashbuckle.AspNetCore | Done | Swagger UI per service in Development |

## Docker Compose (`docker-compose.infrastructure.yml`)

```bash
docker compose -f docker-compose.infrastructure.yml up -d
```

| Container | Port | UI |
|---|---|---|
| `warehouse-loki` | 3100 | — |
| `warehouse-grafana` | 3001 | http://localhost:3001 (admin/admin) |
| `warehouse-jaeger` | 4317, 16686 | http://localhost:16686 |
| `warehouse-redis` | 6379 | — |
| `warehouse-rabbitmq` | 5672, 15672 | http://localhost:15672 (warehouse/warehouse) |
| `warehouse-sqlserver` | 1433 | sa / Warehouse@Dev123 |
| `warehouse-auth-api` | 5001 | — |
| `warehouse-customers-api` | 5002 | — |
| `warehouse-inventory-api` | 5003 | — |
| `warehouse-purchasing-api` | 5004 | — |
| `warehouse-fulfillment-api` | 5005 | — |
| `warehouse-eventlog-api` | 5006 | — |
| `warehouse-nomenclature-api` | 5007 | — |
| `warehouse-production-api` | 5008 | — |
| `warehouse-quality-api` | 5009 | — |
| `warehouse-gateway` | 5000 | — |
| `warehouse-frontend` | 3000 | http://localhost:3000 |

**Total: 17 containers** (9 backend APIs + Gateway + Frontend + 6 infrastructure services).

## Mandatory Infrastructure Rules for New Development

**These rules are MANDATORY. Violating them creates technical debt that blocks future work.**

### Redis Caching

- **When to cache:** All lookup/reference data services (categories, UoM, permissions, roles) MUST cache their list endpoints via `DistributedCacheService<T>`.
- **Pattern:** Cache the full unpaginated DTO list as a single JSON entry. Paginate from the cached list in memory. Invalidate on any write (create/update/delete).
- **Cache key convention:** `{service}:{entity}:all` (e.g., `auth:permissions:all`, `inventory:product-categories:all`)
- **TTL:** Permissions = 5 min, categories/UoM = 30 min. Transactional data (stock levels, movements) MUST NOT be cached.
- **Extension method:** `services.AddWarehouseRedisCache(configuration)` — already called in Customers, Inventory `Program.cs`.
- **Config key:** `ConnectionStrings:Redis` (defaults to `localhost:6379`)

| Service | Cache Key | TTL |
|---|---|---|
| PermissionService (`auth-service` repo) | `auth:permissions:all` | 5 min |
| ProductCategoryService | `inventory:product-categories:all` | 30 min |
| UnitOfMeasureService | `inventory:units-of-measure:all` | 30 min |
| CustomerCategoryService | `customers:customer-categories:all` | 30 min |

### MassTransit Event Publishing

- **When to publish:** All operations that change material state (movements, adjustments, transfers) and key business events (customer created) MUST publish a domain event via `IPublishEndpoint`.
- **Event contracts:** Define as `sealed record` in `src/Warehouse.ServiceModel/Events/`. Use `required` properties. **Include `CorrelationId` property** on the parent event (not on sub-records).
- **Event naming:** `{Entity}{PastTenseVerb}Event` (e.g., `StockMovementRecordedEvent`, `CustomerCreatedEvent`)
- **Fire-and-forget:** Publish only with `PublishWithCorrelationAsync`. It logs a failed publish as a warning and never throws, so no try/catch around it.
- **Extension method:** `services.AddWarehouseMessageBus(configuration)` — already called in Customers, Inventory `Program.cs`. Add to new services that publish events.
- **Config keys:** `RabbitMQ:Host`, `RabbitMQ:Username`, `RabbitMQ:Password`
- **Testing:** Use `services.AddMassTransitTestHarness()` in integration test `ConfigureTestServices` to avoid real RabbitMQ connections.

| Event | Published From | After |
|---|---|---|
| `StockMovementRecordedEvent` | `StockMovementService.RecordAsync`, `InventoryStockEventsConsumer` | SaveChangesAsync |
| `InventoryAdjustmentAppliedEvent` | `InventoryAdjustmentService.ApplyAsync` | CommitAsync |
| `WarehouseTransferCompletedEvent` | `WarehouseTransferService.CompleteAsync` | CommitAsync |
| `CustomerCreatedEvent` | `CustomerService.CreateAsync` | SaveChangesAsync |

### Polly Resilience (Active — typed HttpClients)

- **When to use:** Every typed `HttpClient` that calls another microservice MUST use `AddWarehouseHttpClient<TClient, TImplementation>(baseAddress, forwardBearerToken: true)`.
- **What it includes:** Retry (3 attempts, exponential backoff + jitter), circuit breaker (5 min throughput, 15s break), 10s attempt timeout, 30s total timeout, correlation ID propagation, JWT forwarding.
- **Current typed clients** (per CHG-ENH-007 + CHG-FEAT-009):
  - `IInventoryClient` — used by Purchasing (`SupplierReturnService`), Fulfillment (`PickListService`, `SalesOrderService`, `CustomerReturnService`), Production (`ProductionOrderService`, `MaterialConsumptionService`), Quality (`QualityHoldService`, `InspectionOrderService`)
  - `ICustomerClient` — used by Fulfillment
  - `IQualityClient` — used by Fulfillment `PickListService` (active-hold check)
- **Cross-service authentication via `IUserPermissionService`** is the only inter-service HTTP call that does NOT go through `AddWarehouseHttpClient` (CHG-FIX-001 fixed bearer-token forwarding there).
- **Extension method:** `services.AddWarehouseHttpClient<TClient, TImpl>(baseAddress)` in `Warehouse.Infrastructure`.

### Feature Flags

- **When to use:** Gate any behavior that should be toggleable per environment: database seeding, new features during rollout, experimental endpoints.
- **Flag constants:** Define in `src/Warehouse.Infrastructure/Configuration/FeatureFlags.cs` — never use magic strings.
- **Config section:** `FeatureManagement` in `appsettings.json`. Flags default to `false` if not present — always add them to templates with explicit `true`/`false`.
- **Extension method:** `services.AddWarehouseFeatureFlags()` — already called in Customers, Fulfillment, Production, Purchasing, Quality `Program.cs`. Add to new services that consume flags.
- **Inject:** `IFeatureManager` into any service that needs flag checks.

| Flag | Service | Purpose | Default |
|---|---|---|---|
| `EnableDatabaseSeeding` | Auth.API (`auth-service` repo) | Gates entire `DatabaseSeeder.SeedAsync()` | `true` |
| `EnableSeedDefaultAdmin` | Auth.API (`auth-service` repo) | Gates default admin user creation | `true` |

### Rate Limiting

- Active on the Gateway. Global per-IP: 200 req/min. Named policy `"fixed"`: 100 req/min (for specific route assignment).
- Returns `429 Too Many Requests` when exceeded.

### Correlation IDs (cross-cutting — see also CHG-ENH-006)

- Inbound: `CorrelationIdMiddleware` (first in pipeline) reads `X-Correlation-ID` from request header OR generates a new GUID.
- Storage: Set on `HttpContext.Items["CorrelationId"]` and pushed into the NLog mapped diagnostic scope.
- Outbound HTTP: `CorrelationIdDelegatingHandler` on typed clients appends `X-Correlation-ID` to every outbound call.
- Events: Inject `ICorrelationIdAccessor`; copy `CorrelationId` onto every published MassTransit event.
- Frontend: Axios request interceptor MUST generate per-request UUID and send `X-Correlation-ID` header.
