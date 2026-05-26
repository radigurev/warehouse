# Solution Structure & Project Reference Graph

> Loaded on demand. CLAUDE.md lists the key paths in §Quick Reference.
> Open this file when: creating a new project, moving files, or wiring references.

## Directory Tree

```
Warehouse/
├── CLAUDE.md                                      ← slim entry point
├── .claude/
│   ├── context/                                   ← on-demand context files (this folder)
│   ├── agents/                                    ← project-local agents (pipeline, isa95-validate)
│   └── settings.local.json
├── docs/                                          ← SDD specifications
│   ├── README.md
│   ├── cross-reference-map.md
│   ├── core/                                      ← Core business pipeline specs
│   ├── domain/                                    ← Domain capability specs
│   ├── integration/                               ← External integration specs
│   ├── infrastructure/                            ← Cross-cutting concern specs
│   └── changes/
│       └── _TEMPLATE.md
├── frontend/                                      ← Vue.js 3 SPA (Single Page Application)
│   └── src/
│       ├── app/                                   ← App shell (main.ts, App.vue, router/)
│       ├── features/                              ← Feature domains
│       │   └── auth/                              ← Auth feature (api, types, views, composables, organisms)
│       └── shared/                                ← Cross-feature (stores, atoms, molecules, templates, i18n, composables)
├── src/
│   ├── Warehouse.slnx                             ← .NET 8 solution
│   ├── Databases/
│   │   ├── Warehouse.Auth.DBModel/                ← Auth EF Core entities, AuthDbContext, migrations
│   │   ├── Warehouse.Customers.DBModel/           ← Customers EF Core entities, CustomersDbContext, migrations
│   │   ├── Warehouse.Inventory.DBModel/           ← Inventory EF Core entities, InventoryDbContext, migrations
│   │   ├── Warehouse.Purchasing.DBModel/          ← Purchasing EF Core entities, PurchasingDbContext, migrations
│   │   ├── Warehouse.Fulfillment.DBModel/         ← Fulfillment EF Core entities, FulfillmentDbContext, migrations
│   │   ├── Warehouse.Production.DBModel/          ← Production EF Core entities, ProductionDbContext, migrations
│   │   ├── Warehouse.Quality.DBModel/             ← Quality EF Core entities, QualityDbContext, migrations
│   │   ├── Warehouse.EventLog.DBModel/            ← EventLog EF Core entities (TPT inheritance), EventLogDbContext, migrations
│   │   └── Warehouse.Nomenclature.DBModel/        ← Nomenclature EF Core entities, NomenclatureDbContext, migrations
│   ├── Interfaces/
│   │   ├── Auth/                                  ← port 5001
│   │   ├── Customers/                             ← port 5002
│   │   ├── Inventory/                             ← port 5003
│   │   ├── Purchasing/                            ← port 5004
│   │   ├── Fulfillment/                           ← port 5005
│   │   ├── Production/                            ← port 5008
│   │   ├── Quality/                               ← port 5009
│   │   └── Nomenclature/                          ← port 5007
│   ├── Infrastructure/
│   │   ├── EventLog/
│   │   │   ├── Warehouse.EventLog.API/            ← MassTransit consumers, query endpoints (port 5006)
│   │   │   └── Warehouse.EventLog.API.Tests/
│   │   └── Gateway/
│   │       └── Warehouse.Gateway/                 ← YARP API Gateway (port 5000)
│   ├── Warehouse.Common/                          ← Shared enums, helpers, extensions, ErrorCodes (per domain)
│   ├── Warehouse.Infrastructure/                  ← Cross-cutting middleware, auth, health, MassTransit, sequences, correlation
│   ├── Warehouse.Infrastructure.Tests/
│   ├── Warehouse.GenericFiltering/                ← Reusable IQueryable dynamic filter library
│   ├── Warehouse.Mapping/                         ← AutoMapper profiles (per domain)
│   └── Warehouse.ServiceModel/                    ← DTOs, request/response contracts, event contracts
│       ├── Clients/                               ← Typed HttpClient contracts (IInventoryClient, ICustomerClient, IQualityClient)
│       ├── DTOs/                                  ← per domain
│       ├── Events/                                ← MassTransit domain event records (all implement ICorrelatedEvent)
│       ├── Requests/                              ← per domain
│       └── Responses/                             ← per domain
└── reporting/                                     ← Monthly task reports
```

## Project Reference Graph

```
Warehouse.Auth.API
  ├── Warehouse.Auth.DBModel
  │   └── Warehouse.Common
  ├── Warehouse.Common
  ├── Warehouse.Mapping
  │   ├── Warehouse.ServiceModel
  │   ├── Warehouse.Auth.DBModel
  │   └── Warehouse.Customers.DBModel
  ├── Warehouse.ServiceModel
  └── Warehouse.GenericFiltering
      └── Warehouse.Common

Warehouse.Customers.API
  ├── Warehouse.Customers.DBModel
  │   └── Warehouse.Common
  ├── Warehouse.Common
  ├── Warehouse.Mapping
  ├── Warehouse.ServiceModel
  └── Warehouse.GenericFiltering
      └── Warehouse.Common

Warehouse.Inventory.API
  ├── Warehouse.Inventory.DBModel
  │   └── Warehouse.Common
  ├── Warehouse.Common
  ├── Warehouse.Infrastructure
  ├── Warehouse.Mapping
  ├── Warehouse.ServiceModel
  └── Warehouse.GenericFiltering
      └── Warehouse.Common

Warehouse.EventLog.API
  ├── Warehouse.EventLog.DBModel
  │   └── Warehouse.Common
  ├── Warehouse.Common
  ├── Warehouse.Infrastructure
  ├── Warehouse.Mapping
  └── Warehouse.ServiceModel

Warehouse.Production.API
  ├── Warehouse.Production.DBModel
  ├── Warehouse.Common
  ├── Warehouse.Infrastructure
  ├── Warehouse.Mapping
  ├── Warehouse.ServiceModel             ← uses IInventoryClient (Polly typed HttpClient) for product/BOM/warehouse validation
  └── Warehouse.GenericFiltering

Warehouse.Quality.API
  ├── Warehouse.Quality.DBModel
  ├── Warehouse.Common
  ├── Warehouse.Infrastructure
  ├── Warehouse.Mapping
  ├── Warehouse.ServiceModel             ← uses IInventoryClient for product/warehouse/location/batch validation
  └── Warehouse.GenericFiltering

Warehouse.Fulfillment.API
  └── (... existing references ...)
       └── uses IInventoryClient + ICustomerClient + IQualityClient (CHG-FEAT-009)

Warehouse.Purchasing.API
  └── (... existing references ...)
       └── uses IInventoryClient

Warehouse.Gateway (standalone — no project references)
```

## Reference Rules

- `ServiceModel` / DTO layer has NO references to ORM or infrastructure projects.
- DBModel projects depend only on `Warehouse.Common`.
- Frontend never imports backend code; communicates via the Gateway.
- One class per file; interfaces live in `Interfaces/` folders inside the API project.
