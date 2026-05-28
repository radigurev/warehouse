# Warehouse Management System

A WMS built with .NET 8 microservices and a Vue.js 3 SPA frontend, designed to conform to the **ISA-95 (IEC 62264)** standard for enterprise-operations integration.

## Architecture

- **Backend:** .NET 8 REST API microservices (schema-per-service on shared SQL Server)
- **Frontend:** Vue.js 3 SPA with Vuetify, TypeScript, Pinia, Vue Router, vue-i18n (EN/BG)
- **Auth:** JWT (HMAC-SHA256) with refresh token rotation, RBAC via permissions
- **Database:** SQL Server / LocalDB, single database, schema-per-service isolation (`auth`, `customers`, `inventory`, `purchasing`, `fulfillment`, `production`, `quality`, `eventlog`, `nomenclature`)
- **ORM:** EF Core 8 with separate DbContext per domain
- **Validation:** FluentValidation
- **Mapping:** AutoMapper
- **Logging:** NLog with structured message templates
- **API Versioning:** URL-based (`/api/v1/`)
- **Standard:** ISA-95 / IEC 62264 (Level 3 — Manufacturing Operations Management). Level 4 (Finance, Planning) is integrated via separate projects; see `docs/MICROSERVICES-PLAN.md` §Phase 4.

## Services

| Service | Port | Schema | Domain (ISA-95) | Status |
|---|---|---|---|---|
| Gateway (YARP) | 5000 | — | Cross-cutting (51+ routes) | Implemented |
| Auth API | 5001 | `auth` | Personnel & Authorization | Implemented |
| Customers API | 5002 | `customers` | Business Partner Management | Implemented |
| Inventory API | 5003 | `inventory` | Inventory Operations | Implemented |
| Purchasing API | 5004 | `purchasing` | Procurement Operations | Implemented |
| Fulfillment API | 5005 | `fulfillment` | Fulfillment Operations | Implemented |
| EventLog API | 5006 | `eventlog` | Cross-cutting (event aggregation) | Implemented |
| Nomenclature API | 5007 | `nomenclature` | Cross-cutting (reference data) | Implemented |
| Production API | 5008 | `production` | Production Operations | Implemented |
| Quality API | 5009 | `quality` | Quality Operations | Implemented |
| Frontend SPA | 3000 | — | — | Implemented |
| Planning API | 5011 | `planning` | Business Planning (Level 4) | Planned |
| Reporting API | 5012 | — | Cross-cutting (read-only dashboards) | Planned |
| Admin API | 5013 | `admin` | Cross-cutting (system administration) | Planned |
| **Finance** (external) | — | — | Business Planning (Level 4) | **External — separate project, not part of this solution** |

## Solution Structure

```
Warehouse/
├── docker-compose.platform.yml              Shared infra (SQL, RabbitMQ, Redis, Jaeger, Grafana, Loki) on platform_net
├── docker-compose.warehouse.yml             Warehouse app services + gateway + frontend (joins platform_net)
├── docker/                                  Docker configs (loki, grafana, nginx)
├── docs/                                    SDD specifications & change specs
│   ├── core/                                Core business pipeline specs (12 specs incl. SDD-PROD-001, SDD-QUAL-001, SDD-UI-007)
│   ├── domain/                              Domain capability specs (4 specs)
│   ├── infrastructure/                      Cross-cutting concern specs (7 specs)
│   └── changes/                             Change specs (24+ specs through CHG-FEAT-010)
├── frontend/                                Vue.js 3 SPA
│   └── src/
│       ├── app/                             App shell (main.ts, router)
│       ├── features/                        Feature domains (auth, customers, inventory, purchasing, fulfillment)
│       └── shared/                          Shared components, stores, i18n (EN/BG)
└── src/
    ├── Warehouse.slnx                       .NET 8 solution
    ├── Databases/
    │   ├── Warehouse.Auth.DBModel/          Auth EF Core entities & migrations
    │   ├── Warehouse.Customers.DBModel/     Customers EF Core entities & migrations
    │   ├── Warehouse.Inventory.DBModel/     Inventory EF Core entities & migrations
    │   ├── Warehouse.Purchasing.DBModel/    Purchasing EF Core entities & migrations
    │   ├── Warehouse.Fulfillment.DBModel/   Fulfillment EF Core entities & migrations
    │   ├── Warehouse.Production.DBModel/    Production EF Core entities & migrations
    │   ├── Warehouse.Quality.DBModel/       Quality EF Core entities & migrations
    │   ├── Warehouse.EventLog.DBModel/      EventLog EF Core entities & migrations
    │   └── Warehouse.Nomenclature.DBModel/  Nomenclature EF Core entities & migrations
    ├── Infrastructure/
    │   ├── Gateway/
    │   │   └── Warehouse.Gateway/           YARP reverse proxy (port 5000, 47 routes)
    │   └── EventLog/
    │       ├── Warehouse.EventLog.API/      MassTransit consumers (Auth/Customers/Inventory/Purchasing/Fulfillment/Production/Quality), event queries (port 5006)
    │       └── Warehouse.EventLog.API.Tests/
    ├── Interfaces/
    │   ├── Auth/
    │   │   ├── Warehouse.Auth.API/          Auth controllers, services, middleware (port 5001)
    │   │   └── Warehouse.Auth.API.Tests/
    │   ├── Customers/
    │   │   ├── Warehouse.Customers.API/     Customers controllers & services (port 5002)
    │   │   └── Warehouse.Customers.API.Tests/
    │   ├── Inventory/
    │   │   ├── Warehouse.Inventory.API/     Inventory controllers & services (port 5003)
    │   │   └── Warehouse.Inventory.API.Tests/
    │   ├── Purchasing/
    │   │   ├── Warehouse.Purchasing.API/    Purchasing controllers & services (port 5004)
    │   │   └── Warehouse.Purchasing.API.Tests/
    │   ├── Fulfillment/
    │   │   ├── Warehouse.Fulfillment.API/   Fulfillment controllers & services (port 5005)
    │   │   └── Warehouse.Fulfillment.API.Tests/
    │   ├── Production/
    │   │   ├── Warehouse.Production.API/    Production controllers, services, MassTransit consumers (port 5008)
    │   │   └── Warehouse.Production.API.Tests/
    │   ├── Quality/
    │   │   ├── Warehouse.Quality.API/       Quality controllers, services, MassTransit consumers (port 5009)
    │   │   └── Warehouse.Quality.API.Tests/
    │   └── Nomenclature/
    │       ├── Warehouse.Nomenclature.API/  Nomenclature controllers & services (port 5007)
    │       └── Warehouse.Nomenclature.API.Tests/
    ├── Warehouse.Common/                    Shared enums, helpers, Result pattern
    ├── Warehouse.Infrastructure/            Shared middleware, auth, health checks, sequences
    ├── Warehouse.GenericFiltering/          Dynamic IQueryable filtering
    ├── Warehouse.Mapping/                   AutoMapper profiles
    └── Warehouse.ServiceModel/              DTOs, requests, responses, event contracts
```

## Getting Started

### Prerequisites

- Docker & Docker Compose
- (Optional for local dev) .NET 8 SDK, Node.js 18+, `dotnet-ef` global tool

### Running with Docker (recommended)

The compose is split by concern across two repositories. Shared infrastructure
(SQL Server, RabbitMQ, Redis, Jaeger, Grafana, Loki) lives in this repo's
`docker-compose.platform.yml`. Warehouse app services live in
`docker-compose.warehouse.yml`. **`auth-api` runs from the separate
[`auth-service`](https://github.com/radigurev/auth-service) repo** and joins the
same shared network, so other services reach it at `http://auth-api:8080`. Clone
`auth-service` next to this repo (sibling directory).

```bash
# one-time
docker network create platform_net

# shared infra (from this repo)
docker compose -f docker-compose.platform.yml up -d

# auth (from the auth-service repo)
cd ../auth-service && docker compose up -d && cd -

# warehouse app services (from this repo)
docker compose -f docker-compose.warehouse.yml up
```

No `depends_on` between the three compose stacks (that's not how compose works
across projects). Bring them up in the order above; apps tolerate startup
ordering via Polly retries.

| Service | URL |
|---|---|
| Frontend | http://localhost:3000 |
| API Gateway | http://localhost:5000 |
| Auth API | http://localhost:5001 |
| Customers API | http://localhost:5002 |
| Inventory API | http://localhost:5003 |
| Purchasing API | http://localhost:5004 |
| Fulfillment API | http://localhost:5005 |
| EventLog API | http://localhost:5006 |
| Nomenclature API | http://localhost:5007 |
| Production API | http://localhost:5008 |
| Quality API | http://localhost:5009 |
| Grafana | http://localhost:3001 (admin/admin) |
| Jaeger | http://localhost:16686 |
| RabbitMQ | http://localhost:15672 (warehouse/warehouse) |
| Swagger (per service) | http://localhost:{port}/swagger |

### Default Admin Credentials

The Auth API seeds a default admin user on first startup:

- **Username:** `admin`
- **Password:** `Admin123!`

## Domain Overview

### Auth (7 entities)
Users, Roles, Permissions (RBAC), refresh tokens, audit trail.

### Customers (6 entities)
Customers with categories, multi-currency accounts, addresses, phones, emails.

### Inventory (19 entities)
- **Catalog:** Products, categories, units of measure, BOM, accessories, substitutes
- **Warehouse:** Warehouses, zones, storage locations
- **Stock:** Stock levels, movements, batches
- **Operations:** Inventory adjustments (approval workflow), warehouse transfers, stocktake sessions

### Purchasing (14 entities)
- **Suppliers:** Suppliers, categories, addresses, phones, emails
- **Purchase Orders:** PO header + lines with state machine (Draft → Confirmed → PartiallyReceived → Received → Closed)
- **Goods Receiving:** Receipt header + lines with inspection (accept/reject/quarantine), auto-batch creation
- **Supplier Returns:** Return header + lines with state machine (Draft → Confirmed → Shipped → Completed)
- **Audit:** Immutable purchase event log

### Fulfillment (14 entities)
- **Sales Orders:** SO header + lines with state machine (Draft → Confirmed → Picking → Packed → Shipped → Completed)
- **Pick Lists:** Pick header + lines generated from confirmed SOs
- **Packing:** Parcels + parcel items for packed goods
- **Shipments:** Shipment header + lines + tracking entries with status history
- **Carriers:** Carrier definitions + service levels
- **Customer Returns:** Return header + lines with state machine (Draft → Confirmed → Received → Closed)
- **Audit:** Immutable fulfillment event log

### Production (6 entities)
- **Production Orders (Manufacturing Orders, MO):** Order header + Input/Output lines, status machine (Draft → Released → InProgress → Completed → Closed → Cancelled), BOM-driven line auto-population, MO sequence (`MO-{yyyyMMdd}-{nnnn}`).
- **Material Consumption:** Immutable consumption records, publishes `MaterialConsumedEvent` (Inventory consumer at CHG-FEAT-008).
- **Production Output:** Immutable finished-goods records, publishes `ProductionOutputEvent` (Inventory consumer at CHG-FEAT-008).
- **Work Centers:** Equipment hierarchy (Site → Work Center), CRUD with reference-integrity guard.
- **Production Events:** Immutable audit log + `ProductionEventOccurredEvent` for EventLog.

### Quality (7 entities)
- **Quality Test Definitions:** Versioned tests with kind-aware acceptance criteria (Numeric / Boolean / Visual), Draft → Active → Retired lifecycle, sequence keys `QI` + `QT`.
- **Inspection Orders:** Manual + consumer-driven from `GoodsReceiptCompletedEvent` / `ProductionOutputEvent`, status machine (Draft → InProgress → Completed → Closed → Cancelled), aggregate Passed/Failed/Inconclusive.
- **Inspection Lines + Test Executions:** Immutable execution records, auto-evaluation against acceptance criteria.
- **Quality Holds:** Place / release holds on `(ProductId, BatchId, WarehouseId, LocationId?)` tuple; pick-list generation blocks held products via CHG-FEAT-009.
- **Per-Product Test Requirements:** Explicit `ProductId × QualityTestId` applicability mapping (CHG-FEAT-010) — consumers create inspections only for products with matching requirements.
- **Quality Events:** Immutable audit log + `QualityEventOccurredEvent` for EventLog.

### EventLog (8 entities — TPT)
Centralized immutable operations event log. Consumes domain events from all services via MassTransit (Auth, Customers, Inventory, Purchasing, Fulfillment, Production, Quality) with one TPT child table per source domain.

### Nomenclature (4 entities)
Reference data: Countries, State/Provinces, Cities, Currencies. Seeded on startup. Provides cascading dropdowns for address forms.

## Configuration

All `appsettings.json` files are gitignored. Only `.template` files are tracked. Copy and fill in real values locally. Never commit connection strings, passwords, or API keys.

## Infrastructure (all implemented)

| # | Concern | Technology | Status |
|---|---|---|---|
| 1 | **API Gateway** | YARP 2.3.0 (port 5000, 47 routes) | Done |
| 2 | **Health Checks** | AspNetCore.Diagnostics.HealthChecks (liveness + readiness per service) | Done |
| 3 | **Correlation IDs** | Custom middleware — X-Correlation-ID generation, propagation, NLog enrichment | Done |
| 4 | **Centralized Logging** | NLog → Loki 3.4.2 + Grafana 11.5.2 | Done |
| 5 | **Distributed Tracing** | OpenTelemetry → Jaeger (ASP.NET Core, HttpClient, SQL auto-instrumentation) | Done |
| 6 | **Resilience** | Microsoft.Extensions.Http.Resilience 9.x — `IInventoryClient` (Polly-wrapped, cross-domain — Inventory↔Purchasing/Fulfillment/Production/Quality), `ICustomerClient`, `IQualityClient` (CHG-ENH-007 / CHG-FEAT-009) | Done |
| 7 | **API Documentation** | Swashbuckle.AspNetCore (Swagger per service with JWT Bearer) | Done |
| 8 | **Distributed Cache** | Redis 7.4 (caching permissions, categories, UoM across services) | Done |
| 9 | **Message Broker** | RabbitMQ 4.1 + MassTransit 8.x (20+ domain events across 7 services, EventLog TPT consumers, `InboundCorrelationFilter<T>` propagates inbound correlation IDs to downstream publishes — CHG-ENH-008) | Done |
| 10 | **Rate Limiting** | ASP.NET Core RateLimiting at gateway (200 req/min per IP) | Done |
| 11 | **Feature Flags** | Microsoft.FeatureManagement 4.x (gates DB seeding in Auth + Nomenclature) | Done |
| 12 | **Sequence Generation** | Centralized number generation (15 sequence definitions including `MO`, `QI`, `QT`) | Done |
| 13 | **Centralized Event Log** | EventLog.API — MassTransit consumers for all domain events | Done |

## Development Workflow

The repo uses a 7-phase spec-driven development pipeline orchestrated by `.claude/agents/pipeline.md`:

```
1. spec-writer
2. implement           (backend C#)
3. test                (backend tests)
4. validate            (spec ↔ code ↔ tests)
5. isa95-validate      (project-local agent)
6. implement-frontend    ┐ only when the work touches the SPA
7. ui-validate           ┘ (Chrome DevTools MCP)
```

Cross-cutting rules that apply to EVERY change live in [`CLAUDE.md`](CLAUDE.md) §0.3 — read these before touching code. Topics covered:

- **Backend:** correlation ID propagation, error codes & ProblemDetails contract, JWT/RBAC, sequence generation, domain events with `CorrelationId`, Redis caching policy, ISA-95 compliance.
- **Frontend:** i18n in BOTH `en.ts` and `bg.ts`, modal vs page form mode (`SDD-UI-002`), compact vs comfortable density, back navigation via the shared `useGoBack` composable, navigation strategy / search params (`CHG-REFAC-012`), API error mapping via `getApiErrorMessage`, `X-Correlation-ID` on Axios.

Bulky reference material that is NOT needed for every task lives in `.claude/context/*.md` and is read on demand — see the index in `CLAUDE.md` §0.4.

## Documentation

- [`CLAUDE.md`](CLAUDE.md) — Project instructions, always-active rules, cross-cutting checklist
- [`docs/README.md`](docs/README.md) — SDD specification registry and documentation conventions
- [`docs/cross-reference-map.md`](docs/cross-reference-map.md) — Bidirectional spec ↔ source file mapping
- [`.claude/context/isa95.md`](.claude/context/isa95.md) — Full ISA-95 / IEC 62264 reference (terminology, activity model, compliance rules)
- [`.claude/context/infrastructure.md`](.claude/context/infrastructure.md) — Phase 1.5 infrastructure rules (Redis, MassTransit, Polly, feature flags, correlation IDs)
- [`docs/MICROSERVICES-PLAN.md`](docs/MICROSERVICES-PLAN.md) — Full service roadmap and ISA-95 domain alignment
