# Quick Reference — Key File Paths

> Loaded on demand. Open when you need an exact path for a service, DbContext, or shared library.

| Purpose | Path |
|---|---|
| Solution file | `src/Warehouse.slnx` |
| API Gateway | `src/Infrastructure/Gateway/Warehouse.Gateway/` |
| Auth API | `src/Interfaces/Auth/Warehouse.Auth.API/` |
| Auth API tests | `src/Interfaces/Auth/Warehouse.Auth.API.Tests/` |
| Auth DB models | `src/Databases/Warehouse.Auth.DBModel/Models/` |
| Auth DbContext | `src/Databases/Warehouse.Auth.DBModel/AuthDbContext.cs` |
| Customers API | `src/Interfaces/Customers/Warehouse.Customers.API/` |
| Customers API tests | `src/Interfaces/Customers/Warehouse.Customers.API.Tests/` |
| Customers DB models | `src/Databases/Warehouse.Customers.DBModel/Models/` |
| Customers DbContext | `src/Databases/Warehouse.Customers.DBModel/CustomersDbContext.cs` |
| Inventory API | `src/Interfaces/Inventory/Warehouse.Inventory.API/` |
| Inventory API tests | `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/` |
| Inventory DB models | `src/Databases/Warehouse.Inventory.DBModel/Models/` |
| Inventory DbContext | `src/Databases/Warehouse.Inventory.DBModel/InventoryDbContext.cs` |
| Fulfillment API | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/` |
| Fulfillment API tests | `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API.Tests/` |
| Fulfillment DB models | `src/Databases/Warehouse.Fulfillment.DBModel/Models/` |
| Fulfillment DbContext | `src/Databases/Warehouse.Fulfillment.DBModel/FulfillmentDbContext.cs` |
| Purchasing API | `src/Interfaces/Purchasing/Warehouse.Purchasing.API/` |
| EventLog API | `src/Infrastructure/EventLog/Warehouse.EventLog.API/` |
| EventLog API tests | `src/Infrastructure/EventLog/Warehouse.EventLog.API.Tests/` |
| EventLog DB models | `src/Databases/Warehouse.EventLog.DBModel/Models/` |
| EventLog DbContext | `src/Databases/Warehouse.EventLog.DBModel/EventLogDbContext.cs` |
| DTOs | `src/Warehouse.ServiceModel/DTOs/` |
| Request models | `src/Warehouse.ServiceModel/Requests/` |
| Response models | `src/Warehouse.ServiceModel/Responses/` |
| AutoMapper profiles | `src/Warehouse.Mapping/Profiles/` |
| Shared enums | `src/Warehouse.Common/Enums/` |
| Shared extensions | `src/Warehouse.Common/Extensions/` |
| Error code constants | `src/Warehouse.Common/ErrorCodes/` |
| Event contracts | `src/Warehouse.ServiceModel/Events/` |
| Feature flag constants | `src/Warehouse.Infrastructure/Configuration/FeatureFlags.cs` |
| Infrastructure extensions | `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` |
| Frontend i18n | `frontend/src/shared/i18n/locales/{en,bg}.ts` |
| Frontend shared composables | `frontend/src/shared/composables/` |
| Frontend layout store | `frontend/src/shared/stores/layout.ts` |
| Frontend notification store | `frontend/src/shared/stores/notification.ts` |
| Frontend error helper | `frontend/src/shared/utils/getApiErrorMessage.ts` |
| Frontend routes | `frontend/src/app/router/` |
| Docker Compose | `docker-compose.infrastructure.yml` |
| Docker configs | `docker/` (loki, grafana, nginx, dockerfiles) |
| SDD specs | `docs/` |
| Change template | `docs/changes/_TEMPLATE.md` |
| Reporting | `reporting/YYYY-MM.md` |
