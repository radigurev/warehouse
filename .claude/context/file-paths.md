# Quick Reference — Key File Paths

> Loaded on demand. Open when you need an exact path for a service, DbContext, or shared library.

| Purpose | Path |
|---|---|
| Solution file | `src/Warehouse.slnx` |
| API Gateway | `src/Infrastructure/Gateway/Warehouse.Gateway/` |
| Auth API | `../auth-service/src/Interfaces/Auth/Warehouse.Auth.API/` |
| Auth API tests | `../auth-service/src/Interfaces/Auth/Warehouse.Auth.API.Tests/` |
| Auth DB models | `../auth-service/src/Databases/Warehouse.Auth.DBModel/Models/` |
| Auth DbContext | `../auth-service/src/Databases/Warehouse.Auth.DBModel/AuthDbContext.cs` |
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
| Purchasing API tests | `src/Interfaces/Purchasing/Warehouse.Purchasing.API.Tests/` |
| Purchasing DB models | `src/Databases/Warehouse.Purchasing.DBModel/Models/` |
| Purchasing DbContext | `src/Databases/Warehouse.Purchasing.DBModel/PurchasingDbContext.cs` |
| Production API | `src/Interfaces/Production/Warehouse.Production.API/` |
| Production API tests | `src/Interfaces/Production/Warehouse.Production.API.Tests/` |
| Production DB models | `src/Databases/Warehouse.Production.DBModel/Models/` |
| Production DbContext | `src/Databases/Warehouse.Production.DBModel/ProductionDbContext.cs` |
| Quality API | `src/Interfaces/Quality/Warehouse.Quality.API/` |
| Quality API tests | `src/Interfaces/Quality/Warehouse.Quality.API.Tests/` |
| Quality DB models | `src/Databases/Warehouse.Quality.DBModel/Models/` |
| Quality DbContext | `src/Databases/Warehouse.Quality.DBModel/QualityDbContext.cs` |
| Nomenclature API | `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/` |
| Nomenclature API tests | `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API.Tests/` |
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
| Typed HttpClient contracts | `src/Warehouse.ServiceModel/Clients/` (`IInventoryClient`, `ICustomerClient`, `IQualityClient`) |
| Typed HttpClient impls | `src/Warehouse.Infrastructure/Clients/` |
| Correlation accessor + filter | `src/Warehouse.Infrastructure/Correlation/` (`ICorrelationIdAccessor`, `IMutableCorrelationIdAccessor`, `InboundCorrelationFilter<T>`) |
| Sequence definitions | `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` |
| Feature flag constants | `src/Warehouse.Infrastructure/Configuration/FeatureFlags.cs` |
| Infrastructure extensions | `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` |
| Frontend i18n | `frontend/src/shared/i18n/locales/{en,bg}.ts` |
| Frontend Quality SPA | `frontend/src/features/quality/` |
| Frontend Production SPA | `frontend/src/features/production/` |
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
