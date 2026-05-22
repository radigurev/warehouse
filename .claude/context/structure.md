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
│   │   │   └── Models/                            ← Auth entity models (User, Role, Permission, etc.)
│   │   ├── Warehouse.Customers.DBModel/           ← Customers EF Core entities, CustomersDbContext, migrations
│   │   │   └── Models/                            ← Customer entity models (Customer, Account, etc.)
│   │   ├── Warehouse.Inventory.DBModel/           ← Inventory EF Core entities, InventoryDbContext, migrations
│   │   │   └── Models/                            ← Inventory entity models (Product, StockLevel, Warehouse, etc.)
│   │   ├── Warehouse.Fulfillment.DBModel/         ← Fulfillment EF Core entities, FulfillmentDbContext, migrations
│   │   └── Warehouse.EventLog.DBModel/            ← EventLog EF Core entities, EventLogDbContext, migrations
│   │       └── Models/                            ← Event log entity models (OperationsEvent hierarchy)
│   ├── Interfaces/
│   │   ├── Auth/
│   │   │   ├── Warehouse.Auth.API/                ← Controllers, middleware, DI root
│   │   │   └── Warehouse.Auth.API.Tests/          ← NUnit tests
│   │   ├── Customers/
│   │   │   ├── Warehouse.Customers.API/
│   │   │   └── Warehouse.Customers.API.Tests/
│   │   ├── Inventory/
│   │   │   ├── Warehouse.Inventory.API/
│   │   │   └── Warehouse.Inventory.API.Tests/
│   │   ├── Fulfillment/
│   │   │   ├── Warehouse.Fulfillment.API/
│   │   │   └── Warehouse.Fulfillment.API.Tests/
│   │   └── Purchasing/
│   │       ├── Warehouse.Purchasing.API/
│   │       └── Warehouse.Purchasing.API.Tests/
│   ├── Infrastructure/
│   │   ├── EventLog/
│   │   │   ├── Warehouse.EventLog.API/            ← MassTransit consumers, query endpoints (port 5006)
│   │   │   └── Warehouse.EventLog.API.Tests/
│   │   └── Gateway/
│   │       └── Warehouse.Gateway/                 ← YARP API Gateway (port 5000)
│   ├── Warehouse.Common/                          ← Shared enums, helpers, extensions, ErrorCodes
│   ├── Warehouse.GenericFiltering/                ← Reusable IQueryable dynamic filter library
│   ├── Warehouse.Mapping/                         ← AutoMapper profiles
│   └── Warehouse.ServiceModel/                    ← DTOs, request/response contracts, event contracts
│       ├── DTOs/
│       ├── Events/                                ← MassTransit domain event records
│       ├── Requests/
│       └── Responses/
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

Warehouse.Gateway (standalone — no project references)
```

## Reference Rules

- `ServiceModel` / DTO layer has NO references to ORM or infrastructure projects.
- DBModel projects depend only on `Warehouse.Common`.
- Frontend never imports backend code; communicates via the Gateway.
- One class per file; interfaces live in `Interfaces/` folders inside the API project.
