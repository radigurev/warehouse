# Cross-Reference Map

> Last updated: 2026-12-27
>
> Note: Phase 3 (Production + Quality) complete and all SDD-QUAL-001 open questions resolved via CHG-FEAT-008/009/010 + CHG-ENH-007/008. Finance is an external separate project (see `docs/MICROSERVICES-PLAN.md` §Phase 4 §10).

This document provides a bidirectional mapping between SDD specifications and source files.

## Section 1 — Spec → Source Files

### SDD-AUTH-001 — Authentication and Authorization

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/AuthController.cs` | Controller | Login, refresh, logout endpoints |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/UsersController.cs` | Controller | User CRUD endpoints |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/RolesController.cs` | Controller | Role CRUD endpoints |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/PermissionsController.cs` | Controller | Permission endpoints |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/AuditController.cs` | Controller | Audit log endpoints |
| `src/Interfaces/Auth/Warehouse.Auth.API/Authorization/PermissionAuthorizationHandler.cs` | Middleware | RBAC permission checks |
| `src/Databases/Warehouse.Auth.DBModel/Models/` | Entities | All auth database models |
| `src/Databases/Warehouse.Auth.DBModel/AuthDbContext.cs` | DbContext | Auth EF Core context |

### SDD-UI-001 — Auth Administration SPA

| File | Type | Role |
|---|---|---|
| `frontend/src/app/main.ts` | Entry point | App bootstrap, plugin registration, number field defaults and separators (§2.11) |
| `frontend/src/router/index.ts` | Router | Route definitions, auth guards |
| `frontend/src/stores/auth.ts` | Store | JWT token and session state |
| `frontend/src/api/client.ts` | HTTP client | Axios instance with interceptors |
| `frontend/src/views/LoginView.vue` | View | Login page |
| `frontend/src/views/users/UsersView.vue` | View | User management |
| `frontend/src/views/roles/RolesView.vue` | View | Role management |
| `frontend/src/views/permissions/PermissionsView.vue` | View | Permission management |
| `frontend/src/views/audit/AuditView.vue` | View | Audit log viewer |
| `frontend/src/layouts/DefaultLayout.vue` | Layout | Sidebar + app bar |

### SDD-UI-002 — Form Display Mode (Modal vs Page)

| File | Type | Role |
|---|---|---|
| `frontend/src/stores/layout.ts` | Store | formDisplayMode state and localStorage persistence |
| `frontend/src/router/index.ts` | Router | Page-mode form routes |
| `frontend/src/i18n/locales/en.ts` | i18n | English translations for form display labels |
| `frontend/src/i18n/locales/bg.ts` | i18n | Bulgarian translations for form display labels |
| `frontend/src/components/templates/DefaultLayout.vue` | Layout | Form display toggle in user profile dropdown |
| `frontend/src/components/organisms/UserFormDialog.vue` | Organism | Refactored with mode prop (dialog/page) |
| `frontend/src/components/organisms/ChangePasswordDialog.vue` | Organism | Refactored with mode prop (dialog/page) |
| `frontend/src/components/organisms/UserRolesDialog.vue` | Organism | Refactored with mode prop (dialog/page) |
| `frontend/src/components/organisms/RoleFormDialog.vue` | Organism | Refactored with mode prop (dialog/page) |
| `frontend/src/components/organisms/RolePermissionsDialog.vue` | Organism | Refactored with mode prop (dialog/page) |
| `frontend/src/components/organisms/PermissionFormDialog.vue` | Organism | Refactored with mode prop (dialog/page) |
| `frontend/src/views/users/UsersView.vue` | View | Mode-aware action chip routing |
| `frontend/src/views/roles/RolesView.vue` | View | Mode-aware action chip routing |
| `frontend/src/views/permissions/PermissionsView.vue` | View | Mode-aware action chip routing |
| `frontend/src/views/users/UserCreatePage.vue` | View | Page-mode wrapper for user creation |
| `frontend/src/views/users/UserEditPage.vue` | View | Page-mode wrapper for user editing |
| `frontend/src/views/users/UserPasswordPage.vue` | View | Page-mode wrapper for password change |
| `frontend/src/views/users/UserRolesPage.vue` | View | Page-mode wrapper for role assignment |
| `frontend/src/views/roles/RoleCreatePage.vue` | View | Page-mode wrapper for role creation |
| `frontend/src/views/roles/RoleEditPage.vue` | View | Page-mode wrapper for role editing |
| `frontend/src/views/roles/RolePermissionsPage.vue` | View | Page-mode wrapper for permission assignment |
| `frontend/src/views/permissions/PermissionCreatePage.vue` | View | Page-mode wrapper for permission creation |

### SDD-UI-003 — User Settings

| File | Type | Role |
|---|---|---|
| `frontend/src/stores/auth.ts` | Store | Extended with userId decoded from JWT sub claim |
| `frontend/src/router/index.ts` | Router | Settings routes (/settings, /settings/edit-profile, /settings/change-password) |
| `frontend/src/views/settings/SettingsView.vue` | View | User settings page with profile display |
| `frontend/src/views/settings/SettingsEditProfilePage.vue` | View | Page-mode wrapper for profile editing |
| `frontend/src/views/settings/SettingsChangePasswordPage.vue` | View | Page-mode wrapper for password change |
| `frontend/src/components/organisms/ProfileEditDialog.vue` | Organism | Profile edit form with FormWrapper |
| `frontend/src/components/organisms/ChangePasswordDialog.vue` | Organism | Reused for self-service password change |
| `frontend/src/components/templates/DefaultLayout.vue` | Layout | Settings menu item in user profile dropdown |
| `frontend/src/i18n/locales/en.ts` | i18n | English translations for settings labels |
| `frontend/src/i18n/locales/bg.ts` | i18n | Bulgarian translations for settings labels |

### SDD-CUST-001 — Customers and Accounts

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Customers/Warehouse.Customers.API/Controllers/CustomersController.cs` | Controller | Customer CRUD endpoints |
| `src/Interfaces/Customers/Warehouse.Customers.API/Controllers/CustomerAccountsController.cs` | Controller | Account management endpoints |
| `src/Interfaces/Customers/Warehouse.Customers.API/Controllers/CustomerContactsController.cs` | Controller | Address, phone, email endpoints |
| `src/Interfaces/Customers/Warehouse.Customers.API/Controllers/CustomerCategoriesController.cs` | Controller | Category CRUD endpoints |
| `src/Interfaces/Customers/Warehouse.Customers.API/Services/CustomerService.cs` | Service | Customer business logic |
| `src/Interfaces/Customers/Warehouse.Customers.API/Services/CustomerAccountService.cs` | Service | Account business logic |
| `src/Interfaces/Customers/Warehouse.Customers.API/Services/CustomerContactService.cs` | Service | Contact info business logic |
| `src/Interfaces/Customers/Warehouse.Customers.API/Services/CustomerCategoryService.cs` | Service | Category business logic |
| `src/Databases/Warehouse.Customers.DBModel/Models/` | Entities | All customer database models |
| `src/Databases/Warehouse.Customers.DBModel/CustomersDbContext.cs` | DbContext | Customers EF Core context |
| `src/Warehouse.ServiceModel/DTOs/Customers/` | DTOs | Customer domain DTOs |
| `src/Warehouse.ServiceModel/Requests/Customers/` | Requests | Customer request models |
| `src/Warehouse.Mapping/Profiles/Customers/CustomerMappingProfile.cs` | Mapping | AutoMapper profile |
| `src/Interfaces/Customers/Warehouse.Customers.API.Tests/` | Tests | Unit and integration tests |

### SDD-INV-001 — Products and Catalog

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductsController.cs` | Controller | Product CRUD endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductCategoriesController.cs` | Controller | Product category CRUD endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/UnitsOfMeasureController.cs` | Controller | Unit of measure CRUD endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/BomController.cs` | Controller | Bill of materials endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductAccessoriesController.cs` | Controller | Product accessory endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductSubstitutesController.cs` | Controller | Product substitute endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/ProductService.cs` | Service | Product business logic |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/ProductCategoryService.cs` | Service | Category business logic |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/UnitOfMeasureService.cs` | Service | UoM business logic |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/BomService.cs` | Service | BOM business logic |
| `src/Databases/Warehouse.Inventory.DBModel/Models/Product.cs` | Entity | Product entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/ProductCategory.cs` | Entity | Category entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/UnitOfMeasure.cs` | Entity | UoM entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/BillOfMaterials.cs` | Entity | BOM header entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/BomLine.cs` | Entity | BOM line entity |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/ProductServiceTests.cs` | Test | Product service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/BomServiceTests.cs` | Test | BOM service tests |

### SDD-INV-002 — Stock Management

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StockLevelsController.cs` | Controller | Stock level query endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StockMovementsController.cs` | Controller | Stock movement endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/InventoryAdjustmentsController.cs` | Controller | Adjustment lifecycle endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/BatchesController.cs` | Controller | Batch/lot management endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StockLevelService.cs` | Service | Stock level queries |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StockMovementService.cs` | Service | Movement recording |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/InventoryAdjustmentService.cs` | Service | Adjustment workflow |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/BatchService.cs` | Service | Batch management |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StockLevel.cs` | Entity | Stock level entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StockMovement.cs` | Entity | Movement entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StockReservation.cs` | Entity | What each stock row holds for a pick list line (§2.6) |
| `src/Databases/Warehouse.Inventory.DBModel/Models/InventoryAdjustment.cs` | Entity | Adjustment entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/Batch.cs` | Entity | Batch entity |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/MaterialConsumedEventConsumer.cs` | Consumer | Translates `MaterialConsumedEvent` into a `ProductionConsumption` stock movement (CHG-FEAT-008, §2.5) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/ProductionOutputEventConsumer.cs` | Consumer | Translates `ProductionOutputEvent` into a `ProductionOutput` stock movement (CHG-FEAT-008, §2.5) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/InventoryStockEventsConsumer.cs` | Consumer | Applies shipments, returns and reservations to stock (§2.6) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/StockMovementServiceTests.cs` | Test | Movement service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/InventoryAdjustmentServiceTests.cs` | Test | Adjustment service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/BatchServiceTests.cs` | Test | Batch service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Consumers/InventoryStockEventsConsumerTests.cs` | Test | Negative stock warning and retry of the stock events (§2.6) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Integration/Consumers/StockEventsTests.cs` | Test | Shipments, returns and reservations reach stock (§2.6) |

**Outbound change refs:** `CHG-FEAT-008` — Inventory Consumers for Production Events (introduces `SourceEventId` idempotency + production-event consumers).

### SDD-INV-003 — Warehouse Structure

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/WarehousesController.cs` | Controller | Warehouse CRUD endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ZonesController.cs` | Controller | Zone CRUD endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StorageLocationsController.cs` | Controller | Storage location CRUD endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/WarehouseTransfersController.cs` | Controller | Transfer lifecycle endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/WarehouseService.cs` | Service | Warehouse business logic |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/ZoneService.cs` | Service | Zone business logic |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StorageLocationService.cs` | Service | Location business logic |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/WarehouseTransferService.cs` | Service | Transfer workflow |
| `src/Databases/Warehouse.Inventory.DBModel/Models/WarehouseEntity.cs` | Entity | Warehouse entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/Zone.cs` | Entity | Zone entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StorageLocation.cs` | Entity | Location entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/WarehouseTransfer.cs` | Entity | Transfer entity |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/WarehouseServiceTests.cs` | Test | Warehouse service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/ZoneServiceTests.cs` | Test | Zone service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/WarehouseTransferServiceTests.cs` | Test | Transfer service tests |

### SDD-INV-004 — Stocktaking

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StocktakeSessionsController.cs` | Controller | Stocktake session lifecycle endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StocktakeCountsController.cs` | Controller | Stocktake count entry endpoints |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StocktakeSessionService.cs` | Service | Stocktake session workflow |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StocktakeCountService.cs` | Service | Count entry management |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StocktakeSession.cs` | Entity | Stocktake session entity |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StocktakeCount.cs` | Entity | Count entry entity |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/StocktakeSessionServiceTests.cs` | Test | Stocktake service tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/StocktakeCountServiceTests.cs` | Test | Count entry service tests |

### SDD-INV-005 — Batch Creation on Goods Receipt

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/GoodsReceiptCompletedConsumer.cs` | Consumer | MassTransit consumer for GoodsReceiptCompletedEvent |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/GoodsReceiptLineAcceptedConsumer.cs` | Consumer | MassTransit consumer for GoodsReceiptLineAcceptedEvent |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/ReceiptStockIntakeService.cs` | Service | Shared logic for batch resolution, movement creation, stock level upsert |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Interfaces/IReceiptStockIntakeService.cs` | Interface | Service interface for receipt stock intake |
| `src/Warehouse.ServiceModel/Events/GoodsReceiptCompletedEvent.cs` | Event | MassTransit event contract (existing, consumed here) |
| `src/Warehouse.ServiceModel/Events/GoodsReceiptLineAcceptedEvent.cs` | Event | MassTransit event contract (existing, consumed here) |
| `src/Databases/Warehouse.Inventory.DBModel/Models/Batch.cs` | Entity | Batch entity (existing, created by this flow) |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StockMovement.cs` | Entity | Stock movement entity (existing, created by this flow) |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StockLevel.cs` | Entity | Stock level entity (existing, upserted by this flow) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Consumers/GoodsReceiptCompletedConsumerTests.cs` | Test | Consumer unit tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Consumers/GoodsReceiptLineAcceptedConsumerTests.cs` | Test | Accepted line consumer unit tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/ReceiptStockIntakeServiceTests.cs` | Test | Batch resolution unit tests |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Integration/Consumers/GoodsReceiptStockIntakeTests.cs` | Test | Integration tests with MassTransit test harness |

### SDD-PURCH-001 — Procurement Operations

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/SuppliersController.cs` | Controller | Supplier CRUD endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/SupplierCategoriesController.cs` | Controller | Supplier category CRUD endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/SupplierContactsController.cs` | Controller | Address, phone, email endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/PurchaseOrdersController.cs` | Controller | PO lifecycle endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/PurchaseOrderLinesController.cs` | Controller | PO line management endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/GoodsReceiptsController.cs` | Controller | Goods receiving endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/SupplierReturnsController.cs` | Controller | Supplier return endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/PurchaseEventsController.cs` | Controller | Purchase event history endpoints |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/SupplierService.cs` | Service | Supplier business logic |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/SupplierCategoryService.cs` | Service | Category business logic |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/SupplierContactService.cs` | Service | Contact info business logic |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/PurchaseOrderService.cs` | Service | PO lifecycle and status machine |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/GoodsReceiptService.cs` | Service | Goods receiving business logic |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/ReceivingInspectionService.cs` | Service | Inspection business logic |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/SupplierReturnService.cs` | Service | Supplier return business logic |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/PurchaseEventService.cs` | Service | Event history business logic |
| `src/Databases/Warehouse.Purchasing.DBModel/Models/` | Entities | All purchasing database models |
| `src/Databases/Warehouse.Purchasing.DBModel/PurchasingDbContext.cs` | DbContext | Purchasing EF Core context |
| `src/Warehouse.ServiceModel/DTOs/Purchasing/` | DTOs | Purchasing domain DTOs |
| `src/Warehouse.ServiceModel/Requests/Purchasing/` | Requests | Purchasing request models |
| `src/Warehouse.ServiceModel/Events/GoodsReceiptCompletedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.ServiceModel/Events/SupplierReturnCompletedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.ServiceModel/Events/GoodsReceiptLineAcceptedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.Mapping/Profiles/Purchasing/PurchasingMappingProfile.cs` | Mapping | AutoMapper profile |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API.Tests/` | Tests | Unit and integration tests |

### SDD-FULF-001 — Fulfillment Operations

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/SalesOrdersController.cs` | Controller | SO lifecycle endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/SalesOrderLinesController.cs` | Controller | SO line management endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/PickListsController.cs` | Controller | Pick list generation and execution endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/PackingController.cs` | Controller | Parcel and packing endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/ShipmentsController.cs` | Controller | Shipment dispatch and tracking endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/CarriersController.cs` | Controller | Carrier CRUD endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/CarrierServiceLevelsController.cs` | Controller | Carrier service level endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/CustomerReturnsController.cs` | Controller | Customer return endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/FulfillmentEventsController.cs` | Controller | Fulfillment event history endpoints |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/ProductPricesController.cs` | Controller | Product Price Catalog endpoints (CHG-FEAT-007) |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/ProductPriceService.cs` | Service | Product price CRUD (CHG-FEAT-007) |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/ProductPriceResolver.cs` | Service | Price resolution algorithm (CHG-FEAT-007) |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/SalesOrderService.cs` | Service | SO lifecycle and status machine |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/PickListService.cs` | Service | Pick list generation and execution |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/PackingService.cs` | Service | Packing business logic |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/ShipmentService.cs` | Service | Dispatch and tracking business logic |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/CarrierService.cs` | Service | Carrier business logic |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/CustomerReturnService.cs` | Service | Customer return business logic |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/FulfillmentEventService.cs` | Service | Event history business logic |
| `src/Databases/Warehouse.Fulfillment.DBModel/Models/` | Entities | All fulfillment database models |
| `src/Databases/Warehouse.Fulfillment.DBModel/FulfillmentDbContext.cs` | DbContext | Fulfillment EF Core context |
| `src/Warehouse.ServiceModel/DTOs/Fulfillment/` | DTOs | Fulfillment domain DTOs |
| `src/Warehouse.ServiceModel/Requests/Fulfillment/` | Requests | Fulfillment request models |
| `src/Warehouse.ServiceModel/Events/ShipmentDispatchedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.ServiceModel/Events/CustomerReturnReceivedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.ServiceModel/Events/StockReservationRequestedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.ServiceModel/Events/StockReservationReleasedEvent.cs` | Event | MassTransit event contract |
| `src/Warehouse.Mapping/Profiles/Fulfillment/FulfillmentMappingProfile.cs` | Mapping | AutoMapper profile |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API.Tests/` | Tests | Unit and integration tests |

### SDD-UI-004 — Purchasing Operations SPA

| File | Type | Role |
|---|---|---|
| `frontend/src/features/purchasing/api/purchase-orders.ts` | API | PO CRUD and status action API calls |
| `frontend/src/features/purchasing/api/suppliers.ts` | API | Supplier CRUD API calls |
| `frontend/src/features/purchasing/api/supplier-categories.ts` | API | Supplier category CRUD API calls |
| `frontend/src/features/purchasing/api/supplier-contacts.ts` | API | Supplier address, phone, email API calls |
| `frontend/src/features/purchasing/api/goods-receipts.ts` | API | Goods receipt and inspection API calls |
| `frontend/src/features/purchasing/api/supplier-returns.ts` | API | Supplier return API calls |
| `frontend/src/features/purchasing/api/purchase-events.ts` | API | Purchase event history API calls |
| `frontend/src/features/purchasing/types/purchasing.ts` | Types | TypeScript types for purchasing domain |
| `frontend/src/features/purchasing/composables/*.ts` | Composables | View logic for purchasing views |
| `frontend/src/features/purchasing/views/**/*.vue` | Views | All purchasing view and page components |
| `frontend/src/features/purchasing/components/organisms/*.vue` | Organisms | Form dialogs and inspection dialogs |
| `frontend/src/app/router/purchasing.routes.ts` | Router | Purchasing feature routes |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | English translations (purchasing keys) |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | Bulgarian translations (purchasing keys) |
| `frontend/src/shared/components/templates/DefaultLayout.vue` | Layout | Purchasing nav group in sidebar |

### SDD-UI-005 — Fulfillment Operations SPA

| File | Type | Role |
|---|---|---|
| `frontend/src/features/fulfillment/api/sales-orders.ts` | API | SO CRUD and status action API calls |
| `frontend/src/features/fulfillment/api/pick-lists.ts` | API | Pick list generation and execution API calls |
| `frontend/src/features/fulfillment/api/shipments.ts` | API | Shipment dispatch and tracking API calls |
| `frontend/src/features/fulfillment/api/carriers.ts` | API | Carrier and service level CRUD API calls |
| `frontend/src/features/fulfillment/api/customer-returns.ts` | API | Customer return CRUD and status API calls |
| `frontend/src/features/fulfillment/api/fulfillment-events.ts` | API | Fulfillment event history API calls |
| `frontend/src/features/fulfillment/types/fulfillment.ts` | Types | TypeScript types for fulfillment domain |
| `frontend/src/features/fulfillment/composables/*.ts` | Composables | View logic for fulfillment views |
| `frontend/src/features/fulfillment/views/**/*.vue` | Views | All fulfillment view and page components |
| `frontend/src/features/fulfillment/components/organisms/*.vue` | Organisms | Form, pick, packing, dispatch, and tracking dialogs |
| `frontend/src/app/router/fulfillment.routes.ts` | Router | Fulfillment feature routes |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | English translations (fulfillment keys) |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | Bulgarian translations (fulfillment keys) |
| `frontend/src/shared/components/templates/DefaultLayout.vue` | Layout | Fulfillment nav group in sidebar |

### SDD-EVTLOG-001 — Centralized Event Logging Service

| File | Type | Role |
|---|---|---|
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Program.cs` | Entry point | DI root, MassTransit consumer registration, health checks |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Controllers/EventsController.cs` | Controller | Read-only event query endpoints |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Services/EventQueryService.cs` | Service | Search, get by ID, correlation timeline |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Consumers/AuthAuditLoggedEventConsumer.cs` | Consumer | MassTransit consumer for auth audit events |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Consumers/PurchaseEventOccurredEventConsumer.cs` | Consumer | MassTransit consumer for purchase events |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Consumers/FulfillmentEventOccurredEventConsumer.cs` | Consumer | MassTransit consumer for fulfillment events |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Consumers/InventoryEventOccurredEventConsumer.cs` | Consumer | MassTransit consumer for inventory events |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Consumers/CustomerEventOccurredEventConsumer.cs` | Consumer | MassTransit consumer for customer events |
| `src/Databases/Warehouse.EventLog.DBModel/EventLogDbContext.cs` | DbContext | EF Core TPT configuration |
| `src/Databases/Warehouse.EventLog.DBModel/Models/OperationsEvent.cs` | Entity | Base TPT entity |
| `src/Databases/Warehouse.EventLog.DBModel/Models/AuthEvent.cs` | Entity | Auth derived entity |
| `src/Databases/Warehouse.EventLog.DBModel/Models/PurchaseEvent.cs` | Entity | Purchase derived entity |
| `src/Databases/Warehouse.EventLog.DBModel/Models/FulfillmentEvent.cs` | Entity | Fulfillment derived entity |
| `src/Databases/Warehouse.EventLog.DBModel/Models/InventoryEvent.cs` | Entity | Inventory derived entity |
| `src/Databases/Warehouse.EventLog.DBModel/Models/CustomerEvent.cs` | Entity | Customer derived entity |
| `src/Warehouse.ServiceModel/Events/AuthAuditLoggedEvent.cs` | Event | MassTransit contract |
| `src/Warehouse.ServiceModel/Events/PurchaseEventOccurredEvent.cs` | Event | MassTransit contract |
| `src/Warehouse.ServiceModel/Events/FulfillmentEventOccurredEvent.cs` | Event | MassTransit contract |
| `src/Warehouse.ServiceModel/Events/InventoryEventOccurredEvent.cs` | Event | MassTransit contract |
| `src/Warehouse.ServiceModel/Events/CustomerEventOccurredEvent.cs` | Event | MassTransit contract |
| `src/Warehouse.ServiceModel/DTOs/EventLog/` | DTOs | Event log domain DTOs |
| `src/Warehouse.ServiceModel/Requests/EventLog/SearchEventsRequest.cs` | Request | Unified event search request |
| `src/Warehouse.Mapping/Profiles/EventLog/EventLogMappingProfile.cs` | Mapping | AutoMapper profile |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API.Tests/` | Tests | Unit and integration tests |

### SDD-INFRA-001 — Shared Infrastructure Library

| File | Type | Role |
|---|---|---|
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | Extension | All `Add*` DI registration extension methods |
| `src/Warehouse.Infrastructure/Extensions/WebApplicationExtensions.cs` | Extension | `UseWarehousePipeline` middleware pipeline |
| `src/Warehouse.Infrastructure/Middleware/CorrelationIdMiddleware.cs` | Middleware | Inbound correlation ID handling and NLog context |
| `src/Warehouse.Infrastructure/Middleware/GlobalExceptionHandlerMiddleware.cs` | Middleware | Global exception-to-ProblemDetails handler |
| `src/Warehouse.Infrastructure/Http/CorrelationIdDelegatingHandler.cs` | Handler | Outbound correlation ID propagation |
| `src/Warehouse.Infrastructure/Authorization/RequirePermissionAttribute.cs` | Attribute | Permission attribute for controllers |
| `src/Warehouse.Infrastructure/Authorization/PermissionRequirement.cs` | Requirement | Authorization requirement value object |
| `src/Warehouse.Infrastructure/Authorization/PermissionPolicyProvider.cs` | Provider | Dynamic policy provider for permissions |
| `src/Warehouse.Infrastructure/Authorization/PermissionAuthorizationHandler.cs` | Handler | JWT permission claim evaluator |
| `src/Warehouse.Infrastructure/Controllers/BaseApiController.cs` | Controller | Abstract base with Result-to-ActionResult helpers |
| `src/Warehouse.Infrastructure/Services/BaseEntityService.cs` | Service | Abstract base with EF Core helpers |
| `src/Warehouse.Infrastructure/Services/PrimaryFlagHelper.cs` | Utility | Static primary/default flag management |
| `src/Warehouse.Infrastructure/Configuration/FeatureFlags.cs` | Configuration | Feature flag name constants |
| `src/Warehouse.Infrastructure/Configuration/JwtSettings.cs` | Configuration | Strongly-typed JWT configuration model |
| `src/Warehouse.Common/Models/Result.cs` | Model | Non-generic Result outcome type |
| `src/Warehouse.Common/Models/ResultT.cs` | Model | Generic Result<T> outcome type |
| `src/Warehouse.Common/Interfaces/IEntity.cs` | Interface | Entity marker interface with int Id |

### SDD-PROD-001 — Production Operations (Draft — planned files)

| File | Type | Role |
|---|---|---|
| `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionOrdersController.cs` | Controller | Production order lifecycle endpoints |
| `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionOrderLinesController.cs` | Controller | Production order line endpoints |
| `src/Interfaces/Production/Warehouse.Production.API/Controllers/MaterialConsumptionsController.cs` | Controller | Material consumption recording |
| `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionOutputsController.cs` | Controller | Finished-goods output recording |
| `src/Interfaces/Production/Warehouse.Production.API/Controllers/WorkCentersController.cs` | Controller | Work center CRUD |
| `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionEventsController.cs` | Controller | Production event history queries |
| `src/Interfaces/Production/Warehouse.Production.API/Services/ProductionOrderService.cs` | Service | Production order state machine, BOM-based line population |
| `src/Interfaces/Production/Warehouse.Production.API/Services/MaterialConsumptionService.cs` | Service | Record consumption, publish MaterialConsumedEvent |
| `src/Interfaces/Production/Warehouse.Production.API/Services/ProductionOutputService.cs` | Service | Record output, publish ProductionOutputEvent |
| `src/Interfaces/Production/Warehouse.Production.API/Services/WorkCenterService.cs` | Service | Work center CRUD with reference integrity |
| `src/Interfaces/Production/Warehouse.Production.API/Services/ProductionEventService.cs` | Service | Immutable production event log |
| `src/Interfaces/Production/Warehouse.Production.API/Program.cs` | Composition root | DI registration |
| `src/Databases/Warehouse.Production.DBModel/ProductionDbContext.cs` | DbContext | EF Core context for the production schema |
| `src/Databases/Warehouse.Production.DBModel/Models/ProductionOrder.cs` | Entity | Production order header |
| `src/Databases/Warehouse.Production.DBModel/Models/ProductionOrderLine.cs` | Entity | Production order Input/Output line |
| `src/Databases/Warehouse.Production.DBModel/Models/WorkCenter.cs` | Entity | Work center master data |
| `src/Databases/Warehouse.Production.DBModel/Models/MaterialConsumption.cs` | Entity | Material consumption record |
| `src/Databases/Warehouse.Production.DBModel/Models/ProductionOutput.cs` | Entity | Finished-goods output record |
| `src/Databases/Warehouse.Production.DBModel/Models/ProductionEvent.cs` | Entity | Immutable production event log row |
| `src/Warehouse.ServiceModel/Events/MaterialConsumedEvent.cs` | Event contract | Inventory consumes to write ProductionConsumption StockMovement |
| `src/Warehouse.ServiceModel/Events/ProductionOutputEvent.cs` | Event contract | Inventory consumes to write ProductionOutput StockMovement |
| `src/Warehouse.ServiceModel/Events/ProductionOrderCompletedEvent.cs` | Event contract | Notification of completion |
| `src/Warehouse.ServiceModel/Events/ProductionEventOccurredEvent.cs` | Event contract | EventLog consumer |
| `src/Warehouse.ServiceModel/Clients/IInventoryClient.cs` | Interface | Extended with GetBomByIdAsync |
| `src/Warehouse.ServiceModel/DTOs/Inventory/BomDetailDto.cs` | DTO | Cross-service BOM detail payload |
| `src/Warehouse.Infrastructure/Clients/InventoryClient.cs` | Implementation | Extended with GetBomByIdAsync mapping |
| `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` | Registration | Adds `MO` sequence key |
| `src/Warehouse.Common/ErrorCodes/ProductionErrorCodes.cs` | Constants | All production error code strings |
| `src/Warehouse.Mapping/Profiles/Production/ProductionMappingProfile.cs` | Mapping | AutoMapper profile |
| `src/Interfaces/Production/Warehouse.Production.API.Tests/` | Tests | Unit + integration test project |

## Section 2 — Source File → Specs

| Source File | Spec ID(s) |
|---|---|
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/AuthController.cs` | SDD-AUTH-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/UsersController.cs` | SDD-AUTH-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/RolesController.cs` | SDD-AUTH-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/PermissionsController.cs` | SDD-AUTH-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/AuditController.cs` | SDD-AUTH-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Authorization/PermissionAuthorizationHandler.cs` | SDD-AUTH-001 |
| `src/Databases/Warehouse.Auth.DBModel/Models/*` | SDD-AUTH-001 |
| `src/Databases/Warehouse.Customers.DBModel/Models/*` | SDD-CUST-001 |
| `src/Interfaces/Customers/Warehouse.Customers.API/Controllers/*` | SDD-CUST-001 |
| `src/Interfaces/Customers/Warehouse.Customers.API/Services/*` | SDD-CUST-001 |
| `frontend/src/router/index.ts` | SDD-UI-001, SDD-UI-002, SDD-UI-003 |
| `frontend/src/stores/auth.ts` | SDD-UI-001, SDD-UI-003 |
| `frontend/src/stores/layout.ts` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/api/client.ts` | SDD-UI-001 |
| `frontend/src/views/LoginView.vue` | SDD-UI-001 |
| `frontend/src/views/users/UsersView.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/views/roles/RolesView.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/views/permissions/PermissionsView.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/views/audit/AuditView.vue` | SDD-UI-001 |
| `frontend/src/layouts/DefaultLayout.vue` | SDD-UI-001 |
| `frontend/src/components/templates/DefaultLayout.vue` | SDD-UI-001, SDD-UI-002, SDD-UI-003 |
| `frontend/src/components/organisms/UserFormDialog.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/components/organisms/ChangePasswordDialog.vue` | SDD-UI-001, SDD-UI-002, SDD-UI-003 |
| `frontend/src/components/organisms/UserRolesDialog.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/components/organisms/RoleFormDialog.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/components/organisms/RolePermissionsDialog.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/components/organisms/PermissionFormDialog.vue` | SDD-UI-001, SDD-UI-002 |
| `frontend/src/i18n/locales/en.ts` | SDD-UI-001, SDD-UI-002, SDD-UI-003 |
| `frontend/src/i18n/locales/bg.ts` | SDD-UI-001, SDD-UI-002, SDD-UI-003 |
| `frontend/src/views/users/UserCreatePage.vue` | SDD-UI-002 |
| `frontend/src/views/users/UserEditPage.vue` | SDD-UI-002 |
| `frontend/src/views/users/UserPasswordPage.vue` | SDD-UI-002 |
| `frontend/src/views/users/UserRolesPage.vue` | SDD-UI-002 |
| `frontend/src/views/roles/RoleCreatePage.vue` | SDD-UI-002 |
| `frontend/src/views/roles/RoleEditPage.vue` | SDD-UI-002 |
| `frontend/src/views/roles/RolePermissionsPage.vue` | SDD-UI-002 |
| `frontend/src/views/permissions/PermissionCreatePage.vue` | SDD-UI-002 |
| `frontend/src/views/settings/SettingsView.vue` | SDD-UI-003 |
| `frontend/src/views/settings/SettingsEditProfilePage.vue` | SDD-UI-003 |
| `frontend/src/views/settings/SettingsChangePasswordPage.vue` | SDD-UI-003 |
| `frontend/src/components/organisms/ProfileEditDialog.vue` | SDD-UI-003 |
| `src/Databases/Warehouse.Inventory.DBModel/Models/*` | SDD-INV-001, SDD-INV-002, SDD-INV-003, SDD-INV-004, SDD-INV-005 |
| `src/Databases/Warehouse.Inventory.DBModel/InventoryDbContext.cs` | SDD-INV-001, SDD-INV-002, SDD-INV-003, SDD-INV-004, SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductsController.cs` | SDD-INV-001 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ProductCategoriesController.cs` | SDD-INV-001 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/UnitsOfMeasureController.cs` | SDD-INV-001 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/BomController.cs` | SDD-INV-001 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StockLevelsController.cs` | SDD-INV-002 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StockMovementsController.cs` | SDD-INV-002 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/InventoryAdjustmentsController.cs` | SDD-INV-002 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/BatchesController.cs` | SDD-INV-002 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/WarehousesController.cs` | SDD-INV-003 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/ZonesController.cs` | SDD-INV-003 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StorageLocationsController.cs` | SDD-INV-003 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/WarehouseTransfersController.cs` | SDD-INV-003 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StocktakeSessionsController.cs` | SDD-INV-004 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StocktakeCountsController.cs` | SDD-INV-004 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/*` | SDD-INV-001, SDD-INV-002, SDD-INV-003, SDD-INV-004, SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/GoodsReceiptCompletedConsumer.cs` | SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/GoodsReceiptLineAcceptedConsumer.cs` | SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/InventoryStockEventsConsumer.cs` | SDD-INV-002 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Interfaces/IReceiptStockIntakeService.cs` | SDD-INV-005 |
| `src/Warehouse.Mapping/Profiles/Inventory/InventoryMappingProfile.cs` | SDD-INV-001, SDD-INV-002, SDD-INV-003, SDD-INV-004 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/*` | SDD-INV-001, SDD-INV-002, SDD-INV-003, SDD-INV-004 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Consumers/GoodsReceiptCompletedConsumerTests.cs` | SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Consumers/GoodsReceiptLineAcceptedConsumerTests.cs` | SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Services/ReceiptStockIntakeServiceTests.cs` | SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Integration/Consumers/GoodsReceiptStockIntakeTests.cs` | SDD-INV-005 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Unit/Consumers/InventoryStockEventsConsumerTests.cs` | SDD-INV-002 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API.Tests/Integration/Consumers/StockEventsTests.cs` | SDD-INV-002 |
| `src/Databases/Warehouse.Purchasing.DBModel/Models/*` | SDD-PURCH-001 |
| `src/Databases/Warehouse.Purchasing.DBModel/PurchasingDbContext.cs` | SDD-PURCH-001 |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Controllers/*` | SDD-PURCH-001 |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/*` | SDD-PURCH-001 |
| `src/Warehouse.ServiceModel/DTOs/Purchasing/*` | SDD-PURCH-001 |
| `src/Warehouse.ServiceModel/Requests/Purchasing/*` | SDD-PURCH-001 |
| `src/Warehouse.ServiceModel/Events/GoodsReceiptCompletedEvent.cs` | SDD-PURCH-001, SDD-INV-002, SDD-INV-005 |
| `src/Warehouse.ServiceModel/Events/SupplierReturnCompletedEvent.cs` | SDD-PURCH-001, SDD-INV-002 |
| `src/Warehouse.ServiceModel/Events/GoodsReceiptLineAcceptedEvent.cs` | SDD-PURCH-001, SDD-INV-002, SDD-INV-005 |
| `src/Warehouse.Mapping/Profiles/Purchasing/PurchasingMappingProfile.cs` | SDD-PURCH-001 |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API.Tests/Unit/Services/*` | SDD-PURCH-001 |
| `src/Databases/Warehouse.Fulfillment.DBModel/Models/*` | SDD-FULF-001 |
| `src/Databases/Warehouse.Fulfillment.DBModel/FulfillmentDbContext.cs` | SDD-FULF-001 |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Controllers/*` | SDD-FULF-001 |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/*` | SDD-FULF-001 |
| `src/Warehouse.ServiceModel/DTOs/Fulfillment/*` | SDD-FULF-001 |
| `src/Warehouse.ServiceModel/Requests/Fulfillment/*` | SDD-FULF-001 |
| `src/Warehouse.ServiceModel/Events/ShipmentDispatchedEvent.cs` | SDD-FULF-001, SDD-INV-002 |
| `src/Warehouse.ServiceModel/Events/CustomerReturnReceivedEvent.cs` | SDD-FULF-001, SDD-INV-002 |
| `src/Warehouse.ServiceModel/Events/StockReservationRequestedEvent.cs` | SDD-FULF-001, SDD-INV-002 |
| `src/Warehouse.ServiceModel/Events/StockReservationReleasedEvent.cs` | SDD-FULF-001, SDD-INV-002 |
| `src/Warehouse.Mapping/Profiles/Fulfillment/FulfillmentMappingProfile.cs` | SDD-FULF-001 |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API.Tests/Unit/Services/*` | SDD-FULF-001 |
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | SDD-INFRA-001, SDD-OBS-001, SDD-INFRA-002, SDD-INFRA-003 |
| `src/Warehouse.Infrastructure/Extensions/WebApplicationExtensions.cs` | SDD-INFRA-001 |
| `src/Warehouse.Infrastructure/Middleware/CorrelationIdMiddleware.cs` | SDD-INFRA-001, SDD-OBS-001, SDD-INFRA-002 |
| `src/Warehouse.Infrastructure/Middleware/GlobalExceptionHandlerMiddleware.cs` | SDD-INFRA-001 |
| `src/Warehouse.Infrastructure/Http/CorrelationIdDelegatingHandler.cs` | SDD-INFRA-001, SDD-OBS-001 |
| `src/Warehouse.Infrastructure/Authorization/RequirePermissionAttribute.cs` | SDD-INFRA-001, SDD-AUTH-001 |
| `src/Warehouse.Infrastructure/Authorization/PermissionRequirement.cs` | SDD-INFRA-001, SDD-AUTH-001 |
| `src/Warehouse.Infrastructure/Authorization/PermissionPolicyProvider.cs` | SDD-INFRA-001, SDD-AUTH-001 |
| `src/Warehouse.Infrastructure/Authorization/PermissionAuthorizationHandler.cs` | SDD-INFRA-001, SDD-AUTH-001 |
| `src/Warehouse.Infrastructure/Controllers/BaseApiController.cs` | SDD-INFRA-001 |
| `src/Warehouse.Infrastructure/Services/BaseEntityService.cs` | SDD-INFRA-001 |
| `src/Warehouse.Infrastructure/Services/PrimaryFlagHelper.cs` | SDD-INFRA-001 |
| `src/Warehouse.Infrastructure/Configuration/FeatureFlags.cs` | SDD-INFRA-001 |
| `src/Warehouse.Infrastructure/Configuration/JwtSettings.cs` | SDD-INFRA-001 |
| `src/Warehouse.Common/Models/Result.cs` | SDD-INFRA-001 |
| `src/Warehouse.Common/Models/ResultT.cs` | SDD-INFRA-001 |
| `src/Warehouse.Common/Interfaces/IEntity.cs` | SDD-INFRA-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/nlog.config` | SDD-OBS-001 |
| `src/Interfaces/Customers/Warehouse.Customers.API/nlog.config` | SDD-OBS-001 |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/nlog.config` | SDD-OBS-001 |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/nlog.config` | SDD-OBS-001 |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/nlog.config` | SDD-OBS-001 |
| `src/Gateway/Warehouse.Gateway/nlog.config` | SDD-OBS-001, SDD-INFRA-002 |
| `docker-compose.infrastructure.yml` | SDD-OBS-001, SDD-INFRA-002 |
| `docker/loki/loki-config.yml` | SDD-OBS-001 |
| `docker/grafana/provisioning/datasources/loki.yml` | SDD-OBS-001 |
| `src/Gateway/Warehouse.Gateway/Program.cs` | SDD-INFRA-002 |
| `src/Gateway/Warehouse.Gateway/appsettings.json` | SDD-INFRA-002 |
| `src/Gateway/Warehouse.Gateway/appsettings.json.template` | SDD-INFRA-002 |
| `src/Gateway/Warehouse.Gateway/nlog.config` | SDD-INFRA-002 |
| `src/Gateway/Warehouse.Gateway/Warehouse.Gateway.csproj` | SDD-INFRA-002 |
| `src/Warehouse.Infrastructure/Middleware/CorrelationIdMiddleware.cs` | SDD-INFRA-002 |

### SDD-OBS-001 — Observability (Centralized Logging & Distributed Tracing)

| File | Type | Role |
|---|---|---|
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | Extension | `AddWarehouseTracing()` extension method for OpenTelemetry registration |
| `src/Warehouse.Infrastructure/Middleware/CorrelationIdMiddleware.cs` | Middleware | Sets CorrelationId in NLog scope context for log correlation |
| `src/Warehouse.Infrastructure/Http/CorrelationIdDelegatingHandler.cs` | Handler | Propagates correlation ID to outbound HTTP calls |
| `src/Interfaces/Auth/Warehouse.Auth.API/nlog.config` | Configuration | Auth service NLog targets (console, file, Loki) |
| `src/Interfaces/Customers/Warehouse.Customers.API/nlog.config` | Configuration | Customers service NLog targets |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/nlog.config` | Configuration | Inventory service NLog targets |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/nlog.config` | Configuration | Purchasing service NLog targets |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/nlog.config` | Configuration | Fulfillment service NLog targets |
| `src/Gateway/Warehouse.Gateway/nlog.config` | Configuration | Gateway NLog targets (no EF Core rule, adds Yarp rule) |
| `docker-compose.infrastructure.yml` | Docker | Loki, Grafana, Jaeger container definitions |
| `docker/loki/loki-config.yml` | Configuration | Loki server configuration (retention, schema, storage) |
| `docker/grafana/provisioning/datasources/loki.yml` | Configuration | Grafana Loki data source provisioning |

### SDD-INFRA-002 — API Gateway

| File | Type | Role |
|---|---|---|
| `src/Gateway/Warehouse.Gateway/Program.cs` | Entry point | YARP proxy setup, rate limiting, health aggregation, middleware pipeline |
| `src/Gateway/Warehouse.Gateway/appsettings.json` | Configuration | Route definitions, cluster destinations |
| `src/Gateway/Warehouse.Gateway/appsettings.json.template` | Template | Configuration template with placeholders |
| `src/Gateway/Warehouse.Gateway/nlog.config` | Configuration | NLog targets (console, file, Loki) for gateway logging |
| `src/Gateway/Warehouse.Gateway/Warehouse.Gateway.csproj` | Project | Package references (YARP, NLog, HealthChecks.Uris) |
| `src/Warehouse.Infrastructure/Middleware/CorrelationIdMiddleware.cs` | Middleware | Correlation ID generation and propagation |
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | Extension | Provides `AddWarehouseTracing()` used by gateway |

### SDD-INFRA-003 — Centralized Sequence Generation

| File | Type | Role |
|---|---|---|
| `src/Warehouse.Infrastructure/Sequences/ISequenceGenerator.cs` | Interface | Service interface with `NextAsync` and `NextBatchNumberAsync` |
| `src/Warehouse.Infrastructure/Sequences/SequenceGenerator.cs` | Service | Implementation with raw SQL atomic increment |
| `src/Warehouse.Infrastructure/Sequences/SequenceDefinition.cs` | Configuration | Sequence pattern definition record |
| `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` | Configuration | Built-in definitions for all 12 sequence keys |
| `src/Warehouse.Common/Enums/SequenceResetPolicy.cs` | Enum | Reset policy: `Daily`, `Monthly`, `Never` |
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | Extension | `AddSequenceGenerator<TContext>()` DI registration |
| `src/Databases/Scripts/v1.0.0_AddInfrastructureSequencesTable.sql` | Migration | Shared SQL script for `infrastructure.Sequences` table |
| `src/Warehouse.Infrastructure.Tests/Sequences/SequenceGeneratorTests.cs` | Test | Unit and integration tests for sequence generation |
| `src/Warehouse.Infrastructure.Tests/Sequences/SequenceDefinitionTests.cs` | Test | Validation tests for sequence definitions |

### Section 2 Addendum — New UI Specs

| Source File | Spec ID(s) |
|---|---|
| `frontend/src/features/purchasing/api/*` | SDD-UI-004 |
| `frontend/src/features/purchasing/types/*` | SDD-UI-004 |
| `frontend/src/features/purchasing/composables/*` | SDD-UI-004 |
| `frontend/src/features/purchasing/views/**/*` | SDD-UI-004 |
| `frontend/src/features/purchasing/components/organisms/*` | SDD-UI-004 |
| `frontend/src/app/router/purchasing.routes.ts` | SDD-UI-004 |
| `frontend/src/features/fulfillment/api/*` | SDD-UI-005 |
| `frontend/src/features/fulfillment/types/*` | SDD-UI-005 |
| `frontend/src/features/fulfillment/composables/*` | SDD-UI-005 |
| `frontend/src/features/fulfillment/views/**/*` | SDD-UI-005 |
| `frontend/src/features/fulfillment/components/organisms/*` | SDD-UI-005 |
| `frontend/src/app/router/fulfillment.routes.ts` | SDD-UI-005 |
| `frontend/src/shared/i18n/locales/en.ts` | SDD-UI-001, SDD-UI-002, SDD-UI-003, SDD-UI-004, SDD-UI-005 |
| `frontend/src/shared/i18n/locales/bg.ts` | SDD-UI-001, SDD-UI-002, SDD-UI-003, SDD-UI-004, SDD-UI-005 |
| `frontend/src/shared/components/templates/DefaultLayout.vue` | SDD-UI-001, SDD-UI-002, SDD-UI-003, SDD-UI-004, SDD-UI-005 |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/**/*` | SDD-EVTLOG-001 |
| `src/Databases/Warehouse.EventLog.DBModel/**/*` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/Events/AuthAuditLoggedEvent.cs` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/Events/PurchaseEventOccurredEvent.cs` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/Events/FulfillmentEventOccurredEvent.cs` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/Events/InventoryEventOccurredEvent.cs` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/Events/CustomerEventOccurredEvent.cs` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/DTOs/EventLog/*` | SDD-EVTLOG-001 |
| `src/Warehouse.ServiceModel/Requests/EventLog/*` | SDD-EVTLOG-001 |
| `src/Warehouse.Infrastructure/Sequences/ISequenceGenerator.cs` | SDD-INFRA-003 |
| `src/Warehouse.Infrastructure/Sequences/SequenceGenerator.cs` | SDD-INFRA-003 |
| `src/Warehouse.Infrastructure/Sequences/SequenceDefinition.cs` | SDD-INFRA-003 |
| `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` | SDD-INFRA-003 |
| `src/Warehouse.Common/Enums/SequenceResetPolicy.cs` | SDD-INFRA-003 |
| `src/Databases/Scripts/v1.0.0_AddInfrastructureSequencesTable.sql` | SDD-INFRA-003 |
| `src/Warehouse.Infrastructure.Tests/Sequences/SequenceGeneratorTests.cs` | SDD-INFRA-003 |
| `src/Warehouse.Infrastructure.Tests/Sequences/SequenceDefinitionTests.cs` | SDD-INFRA-003 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/AuditService.cs` | SDD-AUTH-001, SDD-EVTLOG-001 |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/PurchaseEventService.cs` | SDD-PURCH-001, SDD-EVTLOG-001 |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/FulfillmentEventService.cs` | SDD-FULF-001, SDD-EVTLOG-001 |

### SDD-COMP-001 — Multi-Company Support (Planned — cross-domain impact)

| Source File | Spec ID(s) |
|---|---|
| `src/Databases/Warehouse.Auth.DBModel/Models/Company.cs` | SDD-COMP-001 |
| `src/Databases/Warehouse.Auth.DBModel/Models/UserCompany.cs` | SDD-COMP-001 |
| `src/Databases/Warehouse.Auth.DBModel/Models/Role.cs` | SDD-AUTH-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Auth.DBModel/AuthDbContext.cs` | SDD-AUTH-001, SDD-COMP-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/CompaniesController.cs` | SDD-COMP-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/CompanyService.cs` | SDD-COMP-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/UserCompanyService.cs` | SDD-COMP-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/CompanySwitchService.cs` | SDD-COMP-001 |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/ICurrentCompanyProvider.cs` | SDD-COMP-001 |
| `src/Databases/Warehouse.Customers.DBModel/Models/Customer.cs` | SDD-CUST-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Customers.DBModel/CustomersDbContext.cs` | SDD-CUST-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Inventory.DBModel/Models/WarehouseEntity.cs` | SDD-INV-003, SDD-COMP-001 |
| `src/Databases/Warehouse.Inventory.DBModel/Models/Product.cs` | SDD-INV-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Inventory.DBModel/InventoryDbContext.cs` | SDD-INV-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Purchasing.DBModel/Models/Supplier.cs` | SDD-PURCH-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Purchasing.DBModel/PurchasingDbContext.cs` | SDD-PURCH-001, SDD-COMP-001 |
| `src/Databases/Warehouse.Fulfillment.DBModel/FulfillmentDbContext.cs` | SDD-FULF-001, SDD-COMP-001 |
| `src/Warehouse.Infrastructure/Authorization/PermissionAuthorizationHandler.cs` | SDD-AUTH-001, SDD-INFRA-001, SDD-COMP-001 |

### SDD-NOM-001 — Nomenclature Reference Data

| File | Type | Role |
|---|---|---|
| `src/Databases/Warehouse.Nomenclature.DBModel/NomenclatureDbContext.cs` | DbContext | Nomenclature EF Core context |
| `src/Databases/Warehouse.Nomenclature.DBModel/Models/Country.cs` | Entity | Country entity |
| `src/Databases/Warehouse.Nomenclature.DBModel/Models/StateProvince.cs` | Entity | State/province entity |
| `src/Databases/Warehouse.Nomenclature.DBModel/Models/City.cs` | Entity | City entity |
| `src/Databases/Warehouse.Nomenclature.DBModel/Models/Currency.cs` | Entity | Currency entity |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Controllers/CountriesController.cs` | Controller | Country CRUD endpoints |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Controllers/StateProvincesController.cs` | Controller | State/province endpoints |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Controllers/CitiesController.cs` | Controller | City endpoints |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Controllers/CurrenciesController.cs` | Controller | Currency CRUD endpoints |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Services/CountryService.cs` | Service | Country business logic |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Services/StateProvinceService.cs` | Service | State/province business logic |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Services/CityService.cs` | Service | City business logic |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Services/CurrencyService.cs` | Service | Currency business logic |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Services/BaseNomenclatureEntityService.cs` | Service | Shared base for CRUD + caching |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Seeding/NomenclatureSeeder.cs` | Seeder | Feature-flagged reference data seeding |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API/Seeding/SeedEntries.cs` | Seeder | Seed data definitions |
| `src/Warehouse.ServiceModel/DTOs/Nomenclature/` | DTOs | Nomenclature domain DTOs |
| `src/Warehouse.ServiceModel/Requests/Nomenclature/` | Requests | Nomenclature request models |
| `src/Warehouse.Mapping/Profiles/Nomenclature/NomenclatureMappingProfile.cs` | Mapping | AutoMapper profile |
| `src/Interfaces/Nomenclature/Warehouse.Nomenclature.API.Tests/` | Tests | Unit tests |

### SDD-COMP-001 — Multi-Company Support (Draft — No Implementation Yet)

| File | Type | Role |
|---|---|---|
| `src/Databases/Warehouse.Auth.DBModel/Models/Company.cs` | Entity | Company entity (ISA-95 Enterprise) (planned) |
| `src/Databases/Warehouse.Auth.DBModel/Models/UserCompany.cs` | Entity | User-to-company assignment join table (planned) |
| `src/Databases/Warehouse.Auth.DBModel/AuthDbContext.cs` | DbContext | Add Company, UserCompany DbSets + global query filters (modified) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Controllers/CompaniesController.cs` | Controller | Company CRUD endpoints (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/CompanyService.cs` | Service | Company business logic (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/UserCompanyService.cs` | Service | User-company assignment logic (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/CompanySwitchService.cs` | Service | Company switching + token reissue (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/ICurrentCompanyProvider.cs` | Interface | Resolves active CompanyId from JWT (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Validators/Companies/CreateCompanyRequestValidator.cs` | Validator | Company creation validation (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API/Validators/Companies/UpdateCompanyRequestValidator.cs` | Validator | Company update validation (planned) |
| `src/Warehouse.ServiceModel/DTOs/CompanyDto.cs` | DTO | Company domain DTO (planned) |
| `src/Warehouse.ServiceModel/Requests/CreateCompanyRequest.cs` | Request | Company creation request (planned) |
| `src/Warehouse.ServiceModel/Requests/UpdateCompanyRequest.cs` | Request | Company update request (planned) |
| `src/Warehouse.ServiceModel/Requests/SwitchCompanyRequest.cs` | Request | Company switch request (planned) |
| `src/Warehouse.ServiceModel/Events/CompanyCreatedEvent.cs` | Event | MassTransit event contract (planned) |
| `src/Warehouse.ServiceModel/Events/CompanyUpdatedEvent.cs` | Event | MassTransit event contract (planned) |
| `src/Warehouse.Mapping/Profiles/CompanyMappingProfile.cs` | Mapping | AutoMapper profile (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API.Tests/Unit/Services/CompanyServiceTests.cs` | Test | Company service tests (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API.Tests/Unit/Services/UserCompanyServiceTests.cs` | Test | User-company assignment tests (planned) |
| `src/Interfaces/Auth/Warehouse.Auth.API.Tests/Unit/Services/CompanySwitchServiceTests.cs` | Test | Company switching tests (planned) |

### CHG-ENH-001 — Nomenclature Integration Across Consumer Domains (Implemented)

| File | Type | Role |
|---|---|---|
| `frontend/src/shared/api/nomenclature.ts` | API | Shared Nomenclature API calls |
| `frontend/src/shared/composables/useNomenclature.ts` | Composable | Nomenclature data loading and caching |
| `frontend/src/shared/components/molecules/NomenclatureAddressFields.vue` | Component | Cascading Country > State > City dropdowns |
| `src/Warehouse.ServiceModel/DTOs/Customers/CustomerAddressDto.cs` | DTO | Includes `CountryName` field |
| `src/Warehouse.ServiceModel/DTOs/Customers/CustomerAccountDto.cs` | DTO | Includes `CurrencyName` field |
| `src/Warehouse.ServiceModel/DTOs/Purchasing/SupplierAddressDto.cs` | DTO | Includes `CountryName` field |
| `src/Warehouse.ServiceModel/DTOs/Fulfillment/SalesOrderDetailDto.cs` | DTO | Includes `ShippingCountryName` field |
| `src/Warehouse.ServiceModel/DTOs/Fulfillment/ShipmentDetailDto.cs` | DTO | Includes `ShippingCountryName` field |

### CHG-ENH-007 — Cross-Service Validation via Typed HttpClients (Implemented)

| Reference | Spec / File | Role |
|---|---|---|
| `SDD-INFRA-001` §2.12 | System spec | Authoritative addendum — `AddWarehouseHttpClient<TClient,TImpl>` gains opt-in `forwardBearerToken` flag and handler-chain ordering (BearerTokenForwarding before standard resilience) |
| `SDD-INV-002` §2.1.4 | System spec | Authoritative addition — new `GET /api/v1/stock-levels/availability` endpoint documented |
| `SDD-FULF-001` §§2.1.1, 2.1.2, 2.2.1, 2.7.1 | System spec | Reflective — four MUST rules made executable (customer/warehouse/product validation + warehouse-wide stock check) |
| `SDD-PURCH-001` §2.7.2 | System spec | Reflective — supplier-return stock check MUST made executable |
| `CHG-ENH-005` | Sibling change spec | Error code / localization contract — CHG-ENH-007 follows the pattern and adds `CUSTOMER_INACTIVE`, `SERVICE_UNAVAILABLE` |
| `CHG-ENH-006` | Sibling change spec | Correlation ID propagation — CHG-ENH-007 relies on the `CorrelationIdDelegatingHandler` it added |
| `CHG-FIX-001` | Sibling change spec | Introduced `BearerTokenForwardingHandler` — CHG-ENH-007 wraps it via the new opt-in flag on `AddWarehouseHttpClient` |
| `src/Warehouse.ServiceModel/Clients/IInventoryClient.cs` | Interface | Typed-client contract (shared across consumers, no transport deps) |
| `src/Warehouse.ServiceModel/Clients/ICustomerClient.cs` | Interface | Typed-client contract |
| `src/Warehouse.ServiceModel/DTOs/Inventory/StockAvailabilityResponse.cs` | DTO | Warehouse-wide availability response |
| `src/Warehouse.Infrastructure/Clients/InventoryClient.cs` | Implementation | HTTP adapter (Polly + ErrorCodes deps live here, not in ServiceModel) |
| `src/Warehouse.Infrastructure/Clients/CustomerClient.cs` | Implementation | HTTP adapter |
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | Extension | `AddWarehouseHttpClient<TClient,TImpl>` extended with `forwardBearerToken` flag |
| `src/Warehouse.Infrastructure/Authorization/BearerTokenForwardingHandler.cs` | Handler | Forwards inbound JWT on outbound typed-client calls when flag is true |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Controllers/StockLevelsController.cs` | Controller | New `GetAvailableStockAsync` endpoint (warehouse-wide aggregate) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StockLevelService.cs` | Service | New `GetAvailableAsync(warehouseId, productId, ct)` aggregation |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/SalesOrderService.cs` | Service | TODOs replaced — customer / warehouse / product validation calls |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/PickListService.cs` | Service | TODO replaced — warehouse-wide stock availability gate |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/CustomerReturnService.cs` | Service | TODO replaced — customer validation call |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/Services/SupplierReturnService.cs` | Service | TODO replaced — per-line warehouse-wide stock availability gate |
| `src/Warehouse.Common/ErrorCodes/CustomerErrorCodes.cs` | Constants | New `CustomerInactive = "CUSTOMER_INACTIVE"` |
| `src/Warehouse.Common/ErrorCodes/CommonErrorCodes.cs` | Constants | New `ServiceUnavailable = "SERVICE_UNAVAILABLE"` |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template` | Config | New `Services:Inventory:BaseAddress` and `Services:Customers:BaseAddress` keys |
| `src/Interfaces/Purchasing/Warehouse.Purchasing.API/appsettings.json.template` | Config | New `Services:Inventory:BaseAddress` key |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | `errors.CUSTOMER_INACTIVE`, `errors.SERVICE_UNAVAILABLE` |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | `errors.CUSTOMER_INACTIVE`, `errors.SERVICE_UNAVAILABLE` |

### CHG-FEAT-008 — Inventory Consumers for Production Events (Draft)

| Reference | Spec / File | Role |
|---|---|---|
| `SDD-PROD-001` §2.4.1 | System spec | Reflective — "Inventory MUST decrement on MaterialConsumedEvent" becomes executable; forward reference to CHG-FEAT-008 added in Phase 2 |
| `SDD-PROD-001` §2.5.1 | System spec | Reflective — "Inventory MUST increment on ProductionOutputEvent" becomes executable; forward reference to CHG-FEAT-008 added in Phase 2 |
| `SDD-INV-002` | System spec | Authoritative addition — new §2.x "Inbound from Production events" documenting the two consumers, idempotency via `SourceEventId`, reason-code mapping (`ProductionConsumption` / `ProductionOutput`) |
| `SDD-INFRA-001` §2.3 | System spec | Reflective — correlation ID flows from event → consumer logging scope → downstream `StockMovementRecordedEvent` |
| `SDD-EVTLOG-001` | System spec | Reflective — production-event consumers publish `StockMovementRecordedEvent` instances carrying `ProductionOrderNumber` via `ReferenceNumber` |
| `CHG-ENH-006` | Sibling change spec | Correlation ID propagation contract that CHG-FEAT-008 honors in the consumer scope |
| `CHG-ENH-005` | Sibling change spec | Error code / localization contract — CHG-FEAT-008 adds `INVALID_SOURCE_EVENT_ID` following the pattern |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/MaterialConsumedEventConsumer.cs` | Consumer (NEW) | Sign-flips event quantity, calls `IStockMovementService.RecordAsync` with `ReasonCode = ProductionConsumption` |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/ProductionOutputEventConsumer.cs` | Consumer (NEW) | Calls `IStockMovementService.RecordAsync` with `ReasonCode = ProductionOutput` |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Program.cs` | Composition root | Two new `AddConsumer<>()` registrations in MassTransit wiring |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Services/StockMovementService.cs` | Service | Prologue short-circuit on duplicate `SourceEventId`; `DbUpdateException` re-query on unique-filtered-index race |
| `src/Warehouse.ServiceModel/Requests/Inventory/RecordStockMovementRequest.cs` | Request DTO | New optional `SourceEventId` field (max length 100) |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Validators/RecordStockMovementRequestValidator.cs` | Validator | New `MaximumLength(100)` rule on `SourceEventId` with `INVALID_SOURCE_EVENT_ID` code |
| `src/Databases/Warehouse.Inventory.DBModel/Models/StockMovement.cs` | Entity | New nullable `SourceEventId : string?` column |
| `src/Databases/Warehouse.Inventory.DBModel/Configurations/StockMovementConfiguration.cs` | EF Core config | Column mapping + unique filtered index `IX_StockMovement_SourceEventId_Unique` (`WHERE SourceEventId IS NOT NULL`) |
| `src/Databases/Warehouse.Inventory.DBModel/Migrations/*_AddStockMovementSourceEventId.cs` | Migration (NEW) | Adds `SourceEventId` column and unique filtered index |
| `src/Warehouse.Common/ErrorCodes/InventoryErrorCodes.cs` | Constants | New `InvalidSourceEventId = "INVALID_SOURCE_EVENT_ID"` |
| `src/Warehouse.ServiceModel/Events/MaterialConsumedEvent.cs` | Event contract | Source for `MaterialConsumedEventConsumer` (no edit) |
| `src/Warehouse.ServiceModel/Events/ProductionOutputEvent.cs` | Event contract | Source for `ProductionOutputEventConsumer` (no edit) |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | `errors.INVALID_SOURCE_EVENT_ID` |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | `errors.INVALID_SOURCE_EVENT_ID` |

### CHG-ENH-008 — Consumer-Side Correlation Propagation and Negative On-Hand Warning (Draft)

| Reference | Spec / File | Role |
|---|---|---|
| `SDD-INFRA-001` §2.1–2.2 | System spec | Reflective — document composite `CorrelationIdAccessor` + scoped `IMutableCorrelationIdAccessor` + open-generic `InboundCorrelationFilter<T>` pattern wired centrally in `AddWarehouseMessageBus` |
| `SDD-INV-002` §2.5 | System spec | Reflective — note downstream `StockMovementRecordedEvent` / `InventoryEventOccurredEvent` now carry inbound `CorrelationId`; document negative on-hand warning behavior |
| `CHG-FEAT-008` §2.6 B6 / B22, §4 E6, Open Questions Q3 + Q4 | Sibling change spec | Resolved — both intentional v1 deferrals close under CHG-ENH-008; forward references added |
| `CHG-ENH-006` | Sibling change spec | Correlation ID propagation contract extended to inbound consumer flow |
| `SDD-OBS-001` | System spec | Correlation requirements honored across MassTransit consumer boundary |
| `SDD-EVTLOG-001` | System spec | All `*EventOccurredEvent` consumers across services now publish downstream with the inbound `CorrelationId` |
| `src/Warehouse.Infrastructure/Correlation/IMutableCorrelationIdAccessor.cs` | Interface (NEW) | Scoped service exposing settable `CorrelationId` |
| `src/Warehouse.Infrastructure/Correlation/MutableCorrelationIdAccessor.cs` | Implementation (NEW) | Plain holder for the consume-scope correlation value |
| `src/Warehouse.Infrastructure/Correlation/InboundCorrelationFilter.cs` | MassTransit filter (NEW) | Open-generic `IFilter<ConsumeContext<T>>` — copies `context.Message.CorrelationId` onto the scoped mutable accessor when `T` implements `ICorrelatedEvent` |
| `src/Warehouse.Infrastructure/Correlation/CorrelationIdAccessor.cs` | Implementation (MODIFIED) | Becomes composite — prefers `IMutableCorrelationIdAccessor.CorrelationId`, falls back to `HttpContext.Items` |
| `src/Warehouse.Infrastructure/Extensions/ServiceCollectionExtensions.cs` | Composition (MODIFIED) | Register `IMutableCorrelationIdAccessor` (scoped); wire `cfg.UseConsumeFilter(typeof(InboundCorrelationFilter<>), context)` inside `AddWarehouseMessageBus` |
| `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/MaterialConsumedEventConsumer.cs` | Consumer (MODIFIED) | Adds post-record `StockLevel` query keyed by `(ProductId, WarehouseId, LocationId, BatchId)`; emits structured `Warning` per §4 E6 when `QuantityOnHand < 0` |

### SDD-QUAL-001 — Quality Operations (Draft)

| Reference | Spec / File | Role |
|---|---|---|
| `SDD-QUAL-001` | System spec | Authoritative — Quality test definitions, inspection orders, test executions, quality holds, quality events |
| `SDD-INFRA-003` §2.1 | System spec | Reflective — added `QI` (`QI-{yyyyMMdd}-{nnnn}`) and `QT` (`QT-{nnnnnn}`) sequence keys |
| `SDD-EVTLOG-001` §2.2.7 | System spec | Reflective — new `QualityEventOccurredEvent` consumption + TPT `eventlog.QualityEvents` table |
| `SDD-INV-001` §3.1 V10b | System spec | `Product.RequiresInspection` flag (default false); no longer read by Quality.API |
| `SDD-AUTH-001` | System spec | Reflective — 11 quality permissions seeded (`quality-tests:{read,create,update,delete}`, `quality-inspections:{read,create,update,cancel}`, `quality-holds:{read,create,release}`, `quality-events:read`) |
| `CHG-ENH-005` | Sibling change spec | All Quality error codes constants in `QualityErrorCodes.cs`; matching i18n entries in `errors.QUAL_*` |
| `CHG-ENH-006` | Sibling change spec | Every published Quality event carries `CorrelationId` via `PublishWithCorrelationAsync` |
| `CHG-ENH-008` | Sibling change spec | Consumer-side inbound `CorrelationId` propagated automatically by `InboundCorrelationFilter` |
| `CHG-FEAT-008` | Sibling change spec | Idempotency pattern (`SourceEventId` unique filtered index + DbUpdateException race handling) mirrored on `InspectionOrders` |
| `src/Databases/Warehouse.Quality.DBModel/Warehouse.Quality.DBModel.csproj` | Project (NEW) | EF Core entities + `QualityDbContext` on schema `quality` |
| `src/Databases/Warehouse.Quality.DBModel/QualityDbContext.cs` | DbContext (NEW) | Fluent API config for 6 entities, schema `quality`, all explicit table/column names |
| `src/Databases/Warehouse.Quality.DBModel/Models/QualityTest.cs` | Entity (NEW) | Quality test definition with `(Code, Version)` unique key |
| `src/Databases/Warehouse.Quality.DBModel/Models/InspectionOrder.cs` | Entity (NEW) | Inspection order with `SourceEventId` unique filtered index for consumer idempotency |
| `src/Databases/Warehouse.Quality.DBModel/Models/InspectionLine.cs` | Entity (NEW) | Inspection line snapshotting `(QualityTestCode, Version, MeasurementKind)` |
| `src/Databases/Warehouse.Quality.DBModel/Models/TestExecution.cs` | Entity (NEW) | Immutable test execution row (append-only — no PUT/PATCH endpoint) |
| `src/Databases/Warehouse.Quality.DBModel/Models/QualityHold.cs` | Entity (NEW) | Quality hold with unique filtered active-tuple index |
| `src/Databases/Warehouse.Quality.DBModel/Models/QualityEvent.cs` | Entity (NEW) | Immutable quality audit-log row |
| `src/Databases/Warehouse.Quality.DBModel/Migrations/*_InitialQuality.cs` | Migration (NEW) | Initial schema for Quality domain |
| `src/Interfaces/Quality/Warehouse.Quality.API/` | Project (NEW) | Quality.API microservice — 5 controllers, 6 services, 12 validators, 2 consumers, port 5009 |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/QualityTestsController.cs` | Controller (NEW) | CRUD + Activate/Retire/NewVersion |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/InspectionOrdersController.cs` | Controller (NEW) | CRUD + Start/Complete/Close/Cancel + line management |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/TestExecutionsController.cs` | Controller (NEW) | Append-only POST/GET nested under `/inspection-orders/{id}/lines/{lineId}/executions` |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/QualityHoldsController.cs` | Controller (NEW) | Place / Release / Search |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/QualityEventsController.cs` | Controller (NEW) | Read-only audit search |
| `src/Interfaces/Quality/Warehouse.Quality.API/Consumers/GoodsReceiptCompletedEventConsumer.cs` | Consumer (NEW) | Auto-creates inspection orders from Purchasing goods receipts |
| `src/Interfaces/Quality/Warehouse.Quality.API/Consumers/ProductionOutputInspectionConsumer.cs` | Consumer (NEW) | Auto-creates inspection orders from Production outputs |
| `src/Interfaces/Quality/Warehouse.Quality.API/Evaluation/AcceptanceCriteriaEvaluator.cs` | Helper (NEW) | Validates / evaluates Numeric / Boolean / Visual acceptance-criteria JSON |
| `src/Interfaces/Quality/Warehouse.Quality.API.Tests/` | Test project (NEW, empty scaffold) | NUnit + Moq + FluentAssertions + AspNetCore.Mvc.Testing + EFCore.InMemory; Phase 3 fills with tests |
| `src/Warehouse.Common/ErrorCodes/QualityErrorCodes.cs` | Constants (NEW) | All `QUAL_*` and shared error codes referenced by Quality services and validators |
| `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` | Composition (MODIFIED) | Adds `QI` and `QT` sequence rows |
| `src/Warehouse.ServiceModel/Events/QualityInspectionCreatedEvent.cs` | Event contract (NEW) | Published on inspection-order creation |
| `src/Warehouse.ServiceModel/Events/QualityInspectionCompletedEvent.cs` | Event contract (NEW) | Published on inspection-order completion |
| `src/Warehouse.ServiceModel/Events/QualityInspectionFailedEvent.cs` | Event contract (NEW) | Published on Failed/Inconclusive aggregate |
| `src/Warehouse.ServiceModel/Events/QualityHoldPlacedEvent.cs` | Event contract (NEW) | Published on hold placement |
| `src/Warehouse.ServiceModel/Events/QualityHoldReleasedEvent.cs` | Event contract (NEW) | Published on hold release |
| `src/Warehouse.ServiceModel/Events/QualityEventOccurredEvent.cs` | Event contract (NEW) | Consumed by EventLog for centralized audit |
| `src/Databases/Warehouse.EventLog.DBModel/Models/QualityEvent.cs` | Entity (NEW) | TPT derived event entity for Quality domain |
| `src/Databases/Warehouse.EventLog.DBModel/Migrations/*_AddQualityEventTable.cs` | Migration (NEW) | Adds `eventlog.QualityEvents` table |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Consumers/QualityEventOccurredEventConsumer.cs` | Consumer (NEW) | Persists incoming Quality events |
| `src/Infrastructure/EventLog/Warehouse.EventLog.API/Strategies/QualityEventMappingStrategy.cs` | Strategy (NEW) | Maps Quality TPT entity to DTO |
| `src/Warehouse.Mapping/Profiles/Quality/QualityMappingProfile.cs` | Mapping profile (NEW) | Entity ↔ DTO mapping |
| `src/Databases/Warehouse.Inventory.DBModel/Models/Product.cs` | Entity (MODIFIED) | New `RequiresInspection` bool column (default false) |
| `src/Databases/Warehouse.Inventory.DBModel/Migrations/*_AddRequiresInspectionToProduct.cs` | Migration (NEW) | Adds `RequiresInspection` column |
| `src/Interfaces/Auth/Warehouse.Auth.API/Services/DatabaseSeeder.cs` | Seeder (MODIFIED) | Seeds 11 quality permissions |
| `docker-compose.infrastructure.yml` | Compose (MODIFIED) | Adds `quality-api` service (port 5009) + Gateway route wiring |
| `src/Infrastructure/Gateway/Warehouse.Gateway/appsettings.json` | Gateway config (MODIFIED) | Routes `/api/v1/quality-tests`, `/inspection-orders`, `/quality-holds`, `/quality-events` to `quality-cluster` |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | 33 new `errors.QUAL_*` entries |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | 33 new `errors.QUAL_*` entries (Bulgarian translations) |

### CHG-FEAT-009 — Quality Hold Enforcement in Fulfillment Pick-List Generation (Draft)

| Reference | Spec / File | Role |
|---|---|---|
| `SDD-QUAL-001` §2.4.4 / OQ-4 | System spec | Reflective — consumer-side enforcement landed for outbound pick-list flow; OQ-4 marked resolved (other downstream consumers — Shipments, Inventory reservations — remain out of scope) |
| `SDD-QUAL-001` §7.1 | System spec | Authoritative addition — new `GET /api/v1/quality-holds/active-check` endpoint documented with `quality-holds:read` permission |
| `SDD-FULF-001` §2.2.1 | System spec | Authoritative addition — new MUST rule: pick-list generation MUST refuse when any product line references a product on an active quality hold in the SO's warehouse (HTTP 409 `PRODUCT_ON_QUALITY_HOLD`). Hold check runs AFTER stock-availability gate and BEFORE `SaveChangesAsync`. |
| `SDD-INFRA-001` §2.12 | System spec | Reflective — `IQualityClient` added to the roster of `forwardBearerToken: true` typed-client consumers alongside `IInventoryClient` / `ICustomerClient` |
| `CHG-ENH-007` | Sibling change spec | Typed-HttpClient pattern reused (`AddWarehouseHttpClient<TClient,TImpl>` + `forwardBearerToken: true` + Polly resilience). CHG-FEAT-009 is the third consumer of the pattern. |
| `CHG-ENH-006` | Sibling change spec | Correlation ID propagation contract — outbound `IQualityClient` requests inherit `CorrelationIdDelegatingHandler` automatically |
| `CHG-ENH-005` | Sibling change spec | Error code / localization contract — CHG-FEAT-009 adds `PRODUCT_ON_QUALITY_HOLD` following the pattern with matching i18n entries in both locales |
| `SDD-AUTH-001` | System spec | Existing `quality-holds:read` permission reused; no new RBAC scope introduced |
| `src/Warehouse.ServiceModel/Clients/IQualityClient.cs` | Interface (NEW) | Typed-client contract for active-hold lookup (lives in `ServiceModel` per CHG-ENH-007 §7.1 placement rule) |
| `src/Warehouse.ServiceModel/Responses/Quality/ActiveHoldsResponse.cs` | Response (NEW) | Response shape: `{ warehouseId, productId, hasActiveHold, activeHoldCount, holds[] }` |
| `src/Warehouse.ServiceModel/Responses/Quality/ActiveHoldSummary.cs` | Response (NEW) | Per-hold summary: `{ holdId, batchId?, locationId?, reasonCode, placedAtUtc }` |
| `src/Warehouse.Infrastructure/Clients/QualityClient.cs` | Implementation (NEW) | HTTP adapter — maps 200/401/5xx/circuit-open per spec to `Result.Success` / `SERVICE_UNAVAILABLE` |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/QualityHoldsController.cs` | Controller (MODIFIED) | New `GetActiveCheckAsync` action exposing `GET /api/v1/quality-holds/active-check` |
| `src/Interfaces/Quality/Warehouse.Quality.API/Services/QualityHoldService.cs` | Service (MODIFIED) | New `GetActiveHoldsAsync(warehouseId, productId, ct)` method querying live `QualityHold` table (no caching) |
| `src/Warehouse.Common/ErrorCodes/QualityErrorCodes.cs` | Constants (MODIFIED) | New `InvalidProduct = "INVALID_PRODUCT"` constant for the active-check query validation |
| `src/Warehouse.Mapping/Profiles/Quality/QualityMappingProfile.cs` | Mapping (MODIFIED) | New `CreateMap<QualityHold, ActiveHoldSummary>()` with `HoldId <- Id`, `ReasonCode <- Reason` |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/PickListService.cs` | Service (MODIFIED) | `GenerateAsync` adds per-distinct-product hold check after stock-availability gate, before `SaveChangesAsync`; short-circuits on first held product |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Program.cs` | Composition root (MODIFIED) | New `AddWarehouseHttpClient<IQualityClient, QualityClient>(baseAddress, forwardBearerToken: true)` registration |
| `src/Warehouse.Common/ErrorCodes/FulfillmentErrorCodes.cs` | Constants (MODIFIED) | New `ProductOnQualityHold = "PRODUCT_ON_QUALITY_HOLD"` |
| `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template` | Config (MODIFIED) | New `Services:Quality:BaseAddress` key |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | `errors.PRODUCT_ON_QUALITY_HOLD` |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | `errors.PRODUCT_ON_QUALITY_HOLD` (Bulgarian translation) |

### CHG-FEAT-010 — Per-Product Quality Test Requirement Mapping (Draft)

| Reference | Spec / File | Role |
|---|---|---|
| `SDD-QUAL-001` §2.2.4 | System spec | Authoritative rewrite — replace the "all currently-Active QualityTest" Cartesian default in the consumer flow with the per-product requirement query; add MUST rule that consumers MUST NOT create an `InspectionOrder` when no matching requirements exist |
| `SDD-QUAL-001` §7.1 | System spec | Authoritative addition — three new endpoints under `/api/v1/products/{productId}/quality-tests` (POST, DELETE, GET) with `quality-tests:update` / `quality-tests:read` permissions |
| `SDD-QUAL-001` §7.2 | System spec | Authoritative addition — new `quality.ProductQualityTestRequirements` table documented in the schema sketch (columns, types, unique index on `(ProductId, QualityTestId)`, non-unique indexes on `ProductId` and `QualityTestId`) |
| `SDD-QUAL-001` §8 | System spec | Reflective — new `Quality:SeedRequirementsFromExistingTests` configuration key |
| `SDD-QUAL-001` §2.6 | System spec | Reflective — two new event types (`ProductQualityTestRequirementLinked`, `ProductQualityTestRequirementUnlinked`) on `QualityEvent.EventType` |
| `SDD-QUAL-001` OQ-3 | System spec | Reflective — OQ-3 marked RESOLVED by CHG-FEAT-010; per-product mapping replaces Cartesian default |
| `SDD-INV-001` | System spec | Cross-reference — `ProductId` is a cross-context foreign reference; no physical FK; validated via `IInventoryClient.GetProductByIdAsync` |
| `CHG-ENH-005` | Sibling change spec | Error code / localization contract — four new error codes (`PRODUCT_TEST_REQUIREMENT_NOT_FOUND`, `DUPLICATE_PRODUCT_TEST_REQUIREMENT`, `QT_NOT_ACTIVE_FOR_REQUIREMENT`, `INVALID_QT_REQUIREMENT_SCOPE`) with matching i18n entries in both locales |
| `CHG-ENH-007` | Sibling change spec | Typed-HttpClient pattern — `IInventoryClient.GetProductByIdAsync` reused for product validation at link time |
| `CHG-FEAT-008` | Sibling change spec | Consumer idempotency pattern (`SourceEventId`) — unchanged; CHG-FEAT-010 only changes the line-population logic |
| `SDD-AUTH-001` | System spec | Existing `quality-tests:update` and `quality-tests:read` permissions reused; no new RBAC scope introduced |
| `src/Databases/Warehouse.Quality.DBModel/Models/ProductQualityTestRequirement.cs` | Entity (NEW) | New EF entity mapping `(ProductId, QualityTestId)` with `RequiredOn` (string column: `GoodsReceipt` \| `ProductionOutput` \| `Both`), `IsActive`, link/unlink audit columns, and `QualityTest` navigation |
| `src/Databases/Warehouse.Quality.DBModel/QualityDbContext.cs` | DbContext (MODIFIED) | New `DbSet<ProductQualityTestRequirement>` and `ConfigureProductQualityTestRequirement` Fluent API method |
| `src/Databases/Warehouse.Quality.DBModel/QualityDbContext.cs` `ConfigureProductQualityTestRequirement` | EF config (MODIFIED) | Fluent API mapping — table `quality.ProductQualityTestRequirements`, unique filtered index `UQ_ProductQualityTestRequirements_Product_Test_Active WHERE IsActive = 1`, non-unique indexes on `ProductId` and `QualityTestId`, FK to `QualityTests(Id)` with `ON DELETE NO ACTION` |
| `src/Databases/Warehouse.Quality.DBModel/Migrations/20260526130308_AddProductQualityTestRequirements.cs` | Migration (NEW) | Creates table and indexes. No automatic seed — operators backfill via the admin bulk endpoint (`POST /api/v1/admin/quality-test-requirements/bulk`) |
| `src/Interfaces/Quality/Warehouse.Quality.API/Interfaces/IProductQualityTestRequirementService.cs` | Service interface (NEW) | `LinkAsync` / `UnlinkAsync` / `ListAsync` contracts |
| `src/Interfaces/Quality/Warehouse.Quality.API/Services/ProductQualityTestRequirementService.cs` | Service (NEW) | Link (validate product via `IInventoryClient`, validate test status Active, insert or re-activate row, publish `QualityEvent`), Unlink (soft delete + publish event), List (filtered query) |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/ProductQualityTestsController.cs` | Controller (NEW) | `POST` / `DELETE` / `GET` actions under `api/v1/products/{productId}/quality-tests` |
| `src/Interfaces/Quality/Warehouse.Quality.API/Controllers/QualityTestRequirementsAdminController.cs` | Controller (NEW) | Admin bulk endpoint `POST /api/v1/admin/quality-test-requirements/bulk` (idempotent Cartesian backfill) |
| `src/Interfaces/Quality/Warehouse.Quality.API/Validators/LinkProductQualityTestRequestValidator.cs` | Validator (NEW) | FluentValidation for `qualityTestId > 0` and `requiredOn` membership |
| `src/Interfaces/Quality/Warehouse.Quality.API/Validators/BulkLinkProductQualityTestsRequestValidator.cs` | Validator (NEW) | FluentValidation for non-empty `productIds` / `qualityTestIds` and `requiredOn` membership |
| `src/Interfaces/Quality/Warehouse.Quality.API/Constants/QualityTestRequirementScope.cs` | Constants (NEW) | Trigger-scope string constants (`GoodsReceipt`, `ProductionOutput`, `Both`) plus `IsValid(string?)` helper |
| `src/Interfaces/Quality/Warehouse.Quality.API/Constants/QualityEventTypes.cs` | Constants (MODIFIED) | New: `RequirementLinked = "ProductQualityTestRequirementLinked"`, `RequirementUnlinked = "ProductQualityTestRequirementUnlinked"` |
| `src/Interfaces/Quality/Warehouse.Quality.API/Constants/QualityEntityTypes.cs` | Constants (MODIFIED) | New: `ProductQualityTestRequirement = "ProductQualityTestRequirement"` |
| `src/Interfaces/Quality/Warehouse.Quality.API/Consumers/GoodsReceiptCompletedEventConsumer.cs` | Consumer (MODIFIED) | `BuildInitialLinesAsync` replaces the unfiltered `QualityTests WHERE Status=Active` query with a join against `ProductQualityTestRequirements`; removes `// TODO(OQ-3)` comment; short-circuits when zero requirements match across all inspectable lines (no InspectionOrder created) |
| `src/Interfaces/Quality/Warehouse.Quality.API/Consumers/ProductionOutputInspectionConsumer.cs` | Consumer (MODIFIED) | Same predicate change as above for `ProductionOutput` scope; short-circuits when zero requirements match for the produced product (no InspectionOrder created); removes `// TODO(OQ-3)` comment |
| `src/Warehouse.ServiceModel/DTOs/Quality/ProductQualityTestRequirementDto.cs` | DTO (NEW) | Response shape: `{ id, productId, qualityTestId, qualityTestCode, qualityTestName, qualityTestStatus, requiredOn, isActive, createdAtUtc, deactivatedAtUtc }` |
| `src/Warehouse.ServiceModel/Requests/Quality/LinkProductQualityTestRequest.cs` | Request (NEW) | `{ qualityTestId: int, requiredOn: "GoodsReceipt" \| "ProductionOutput" \| "Both" }` |
| `src/Warehouse.ServiceModel/Requests/Quality/BulkLinkProductQualityTestsRequest.cs` | Request (NEW) | `{ productIds: int[], qualityTestIds: int[], requiredOn: ... }` for the admin bulk endpoint |
| `src/Warehouse.Mapping/Profiles/Quality/QualityMappingProfile.cs` | Mapping (MODIFIED) | `CreateMap<ProductQualityTestRequirement, ProductQualityTestRequirementDto>()` with member resolution for `QualityTestCode` and `QualityTestName` from the navigation property |
| `src/Warehouse.Common/ErrorCodes/QualityErrorCodes.cs` | Constants (MODIFIED) | New: `QtNotActiveForRequirement`, `DuplicateProductTestRequirement`, `ProductTestRequirementNotFound`, `InvalidQtRequirementScope` |
| `src/Warehouse.Common/Models/ResultT.cs` | Models (MODIFIED) | New overload `Result<T>.Success(value, statusCode)` enabling controllers to disambiguate 201-Created from 200-OK on the re-activation path |
| `frontend/src/shared/i18n/locales/en.ts` | i18n | New entries `errors.PRODUCT_QT_REQUIREMENT_NOT_FOUND`, `errors.DUPLICATE_PRODUCT_QT_REQUIREMENT`, `errors.QT_NOT_ACTIVE_FOR_REQUIREMENT`, `errors.INVALID_REQUIRED_ON_SCOPE` |
| `frontend/src/shared/i18n/locales/bg.ts` | i18n | Bulgarian translations of the same four error keys |
| `frontend/src/features/inventory/views/products/ProductDetailView.vue` | View (MODIFIED) | "Required Tests" tab with the list, the add dialog and the remove button (`SDD-UI-007` §2.6) |
| `frontend/src/features/inventory/composables/useProductDetailView.ts` | Composable (MODIFIED) | Loads, adds and removes the product's required tests for the "Required Tests" tab (`SDD-UI-007` §2.6) |
| `frontend/src/features/quality/api/qualityTests.ts` | API client (MODIFIED) | Product requirement calls `getProductQualityTests`, `linkProductQualityTest`, `unlinkProductQualityTest` |
| `frontend/src/features/quality/types/quality.ts` | Types (MODIFIED) | Product requirement types `QualityTestRequirementScope`, `ProductQualityTestRequirementDto`, `LinkProductQualityTestRequest` |
| `src/Infrastructure/Gateway/Warehouse.Gateway/appsettings.json.template` | Config (MODIFIED) | New `product-quality-tests-route` to `quality-cluster` (`SDD-INFRA-002` §2.1) |
