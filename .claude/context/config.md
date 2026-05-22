# Configuration Keys & API Endpoints

> Loaded on demand. Open this file when: adding a config key, looking up a service port, or finding endpoint docs.

## Configuration Keys

Real values live in service-local `appsettings.json` (gitignored). Templates with `<PLACEHOLDER>` values live in `appsettings.json.template`.

| Key | Used By | Default | Description |
|---|---|---|---|
| `ConnectionStrings:WarehouseDb` | Auth, Customers, Inventory, Fulfillment, Purchasing | — | SQL Server connection string |
| `ConnectionStrings:Redis` | Auth, Customers, Inventory | `localhost:6379` | Redis distributed cache |
| `Jwt:SecretKey` | All APIs | — | HMAC-SHA256 signing key (min 32 chars) |
| `Jwt:Issuer` | All APIs | `Warehouse.Auth.API` | JWT token issuer |
| `Jwt:Audience` | All APIs | `Warehouse` | JWT token audience |
| `Jwt:AccessTokenExpirationMinutes` | Auth | `30` | Access token lifetime |
| `Jwt:RefreshTokenExpirationDays` | Auth | `7` | Refresh token lifetime |
| `RabbitMQ:Host` | Customers, Inventory, Fulfillment, Purchasing | `localhost` | RabbitMQ host |
| `RabbitMQ:Username` | Customers, Inventory, Fulfillment, Purchasing | `warehouse` | RabbitMQ credentials |
| `RabbitMQ:Password` | Customers, Inventory, Fulfillment, Purchasing | `warehouse` | RabbitMQ credentials |
| `OpenTelemetry:OtlpEndpoint` | All APIs, Gateway | `http://localhost:4317` | Jaeger OTLP endpoint |
| `FeatureManagement:EnableDatabaseSeeding` | Auth | `true` | Gate database seeder |
| `FeatureManagement:EnableSeedDefaultAdmin` | Auth | `true` | Gate admin user seed |
| `HealthChecks:AuthApi` | Gateway | `http://localhost:5001` | Auth health check URL (overridden in Docker) |
| `HealthChecks:CustomersApi` | Gateway | `http://localhost:5002` | Customers health check URL |
| `HealthChecks:InventoryApi` | Gateway | `http://localhost:5003` | Inventory health check URL |

## API Endpoints (service ports & spec pointers)

| Service | Port | Spec |
|---|---|---|
| **Gateway (YARP)** | 5000 | `docs/infrastructure/SDD-INFRA-002-api-gateway.md` |
| **Auth API** | 5001 | `docs/infrastructure/SDD-AUTH-001-authentication-and-authorization.md` |
| **Customers API** | 5002 | `docs/domain/SDD-CUST-001-customers-and-accounts.md` |
| **Inventory API** | 5003 | `docs/core/SDD-INV-001-products-and-catalog.md`, `SDD-INV-002-stock-management.md`, `SDD-INV-003-warehouse-structure.md`, `SDD-INV-004-stocktaking.md` |
| **Fulfillment API** | (per docker compose) | `docs/core/SDD-FULF-001-fulfillment-operations.md`, `docs/core/SDD-UI-005-fulfillment-spa.md` |
| **Purchasing API** | (per docker compose) | `docs/core/SDD-PURCH-001-procurement-operations.md`, `docs/core/SDD-UI-004-purchasing-spa.md` |
| **EventLog API** | 5006 | `docs/infrastructure/SDD-EVTLOG-001-centralized-event-logging.md` |
| **Frontend (Vue SPA)** | 3000 | `docs/core/SDD-UI-001-auth-administration-spa.md` + per-feature SPA specs |

All `/api/v1/*` requests go through the Gateway. Direct service ports exist only for local dev / health checks.
