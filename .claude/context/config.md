# Configuration Keys & API Endpoints

> Loaded on demand. Open this file when: adding a config key, looking up a service port, or finding endpoint docs.

## Configuration Keys

Real values live in service-local `appsettings.json` (gitignored). Templates with `<PLACEHOLDER>` values live in `appsettings.json.template`.

| Key | Used By | Default | Description |
|---|---|---|---|
| `ConnectionStrings:WarehouseDb` | All APIs | — | SQL Server connection string |
| `ConnectionStrings:Redis` | All APIs (cache-eligible) | `localhost:6379` | Redis distributed cache |
| `Jwt:SecretKey` | All APIs | — | HMAC-SHA256 signing key (min 32 chars) |
| `Jwt:Issuer` | All APIs | `Warehouse.Auth.API` | JWT token issuer |
| `Jwt:Audience` | All APIs | `Warehouse` | JWT token audience |
| `Jwt:AccessTokenExpirationMinutes` | Auth | `30` | Access token lifetime |
| `Jwt:RefreshTokenExpirationDays` | Auth | `7` | Refresh token lifetime |
| `RabbitMQ:Host` | All APIs (event publishers + consumers) | `localhost` | RabbitMQ host |
| `RabbitMQ:Username` | All APIs | `warehouse` | RabbitMQ credentials |
| `RabbitMQ:Password` | All APIs | `warehouse` | RabbitMQ credentials |
| `OpenTelemetry:OtlpEndpoint` | All APIs, Gateway | `http://localhost:4317` | Jaeger OTLP endpoint |
| `Services:Inventory:BaseAddress` | Purchasing, Fulfillment, Production, Quality | — | Typed `IInventoryClient` (Polly + JWT-forward) per CHG-ENH-007 |
| `Services:Customers:BaseAddress` | Fulfillment | — | Typed `ICustomerClient` per CHG-ENH-007 |
| `Services:Quality:BaseAddress` | Fulfillment | — | Typed `IQualityClient` per CHG-FEAT-009 (pick-list hold check) |
| `PermissionValidation:AuthApiBaseAddress` | All API services | — | Realtime permission validation via Auth (CHG-ENH-004) |
| `FeatureManagement:EnableDatabaseSeeding` | Auth (`auth-service` repo) | `true` | Gate database seeder |
| `FeatureManagement:EnableSeedDefaultAdmin` | Auth (`auth-service` repo) | `true` | Gate admin user seed |
| `HealthChecks:{Service}Api` | Gateway | `http://{service}-api:8080` | Per-service health check URLs (Auth, Customers, Inventory, Purchasing, Fulfillment, Production, Quality, EventLog, Nomenclature) |

## API Endpoints (service ports & spec pointers)

| Service | Port | Spec |
|---|---|---|
| **Gateway (YARP)** | 5000 | `docs/infrastructure/SDD-INFRA-002-api-gateway.md` |
| **Auth API** | 5001 | `docs/infrastructure/SDD-AUTH-001-authentication-and-authorization.md` |
| **Customers API** | 5002 | `docs/domain/SDD-CUST-001-customers-and-accounts.md` |
| **Inventory API** | 5003 | `docs/core/SDD-INV-001`, `SDD-INV-002`, `SDD-INV-003`, `SDD-INV-004`, `SDD-INV-005` |
| **Purchasing API** | 5004 | `docs/core/SDD-PURCH-001-procurement-operations.md`, `docs/core/SDD-UI-004-purchasing-spa.md` |
| **Fulfillment API** | 5005 | `docs/core/SDD-FULF-001-fulfillment-operations.md`, `docs/core/SDD-UI-005-fulfillment-spa.md` |
| **EventLog API** | 5006 | `docs/infrastructure/SDD-EVTLOG-001-centralized-event-logging.md` |
| **Nomenclature API** | 5007 | `docs/domain/SDD-NOM-001-nomenclature-reference-data.md` |
| **Production API** | 5008 | `docs/core/SDD-PROD-001-production-operations.md` |
| **Quality API** | 5009 | `docs/core/SDD-QUAL-001-quality-operations.md`, `docs/core/SDD-UI-007-quality-spa.md` |
| **Frontend (Vue SPA)** | 3000 | `docs/core/SDD-UI-001`, `SDD-UI-004`, `SDD-UI-005`, `SDD-UI-007` + per-feature specs |

All `/api/v1/*` requests go through the Gateway. Direct service ports exist only for local dev / health checks.
