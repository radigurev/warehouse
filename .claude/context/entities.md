# Domain Entities — Tables, Schemas, Cross-Context Rules

> Loaded on demand. Open this file when: adding a new entity, joining across schemas, or writing migrations.
> Cross-context FK rule: cross-DbContext FKs are plain INT columns — **no EF navigation properties**.

## Auth Domain (`Warehouse.Auth.DBModel` — `AuthDbContext`, in the `auth-service` repo)

| Entity | Schema | Table | Description |
|---|---|---|---|
| User | auth | Users | Application users |
| Role | auth | Roles | Authorization roles |
| Permission | auth | Permissions | Granular resource-action permissions |
| UserRole | auth | UserRoles | User-to-role join table |
| RolePermission | auth | RolePermissions | Role-to-permission join table |
| RefreshToken | auth | RefreshTokens | JWT refresh token storage |
| UserActionLog | auth | UserActionLogs | Immutable audit trail |

## Customers Domain (`Warehouse.Customers.DBModel` — `CustomersDbContext`)

| Entity | Schema | Table | Description |
|---|---|---|---|
| Customer | customers | Customers | Core customer entity |
| CustomerCategory | customers | CustomerCategories | Customer classification |
| CustomerAccount | customers | CustomerAccounts | Multi-currency accounts |
| CustomerAddress | customers | CustomerAddresses | Physical addresses |
| CustomerPhone | customers | CustomerPhones | Phone numbers |
| CustomerEmail | customers | CustomerEmails | Email addresses |

**Cross-context FKs:** `Customer.CreatedByUserId` / `ModifiedByUserId` reference `auth.Users` — plain FK columns, **no EF navigation**.

## Inventory Domain (`Warehouse.Inventory.DBModel` — `InventoryDbContext`)

| Entity | Schema | Table | Description |
|---|---|---|---|
| Product | inventory | Products | Product catalog item |
| ProductCategory | inventory | ProductCategories | Hierarchical product classification |
| UnitOfMeasure | inventory | UnitsOfMeasure | Measurement units (kg, pcs, etc.) |
| BillOfMaterials | inventory | BillOfMaterials | BOM header (parent product) |
| BomLine | inventory | BomLines | BOM line (child product + quantity) |
| ProductAccessory | inventory | ProductAccessories | Related product lookup |
| ProductSubstitute | inventory | ProductSubstitutes | Interchangeable product lookup |
| WarehouseEntity | inventory | Warehouses | Physical warehouse definition |
| Zone | inventory | Zones | Area within a warehouse |
| StorageLocation | inventory | StorageLocations | Specific storage position (row/shelf/bin) |
| StockLevel | inventory | StockLevels | Current quantity per product/warehouse/location |
| StockMovement | inventory | StockMovements | Immutable record of quantity changes |
| StockReservation | inventory | StockReservations | Quantity a stock level holds for one pick list line |
| Batch | inventory | Batches | Lot/batch with expiry tracking |
| InventoryAdjustment | inventory | InventoryAdjustments | Adjustment header with approval workflow |
| InventoryAdjustmentLine | inventory | InventoryAdjustmentLines | Adjustment line (product/location/quantity) |
| WarehouseTransfer | inventory | WarehouseTransfers | Inter-warehouse transfer header |
| WarehouseTransferLine | inventory | WarehouseTransferLines | Transfer line (product/quantity/locations) |
| StocktakeSession | inventory | StocktakeSessions | Physical count event |
| StocktakeCount | inventory | StocktakeCounts | Individual count entry per product/location |

**Cross-context FKs:** `CreatedByUserId` / `ModifiedByUserId` → `auth.Users`. Plain FK, no EF navigation. `StockReservation.SalesOrderId` → `fulfillment.SalesOrders` and `StockReservation.PickListLineId` → `fulfillment.PickListLines` are plain INT references.

## Fulfillment Domain (`Warehouse.Fulfillment.DBModel` — `FulfillmentDbContext`)

| Entity | Schema | Table | Description |
|---|---|---|---|
| SalesOrder | fulfillment | SalesOrders | Customer order requesting material shipment |
| SalesOrderLine | fulfillment | SalesOrderLines | Line item (product/quantity/price) within a sales order |
| PickList | fulfillment | PickLists | Pick instruction generated from a confirmed SO |
| PickListLine | fulfillment | PickListLines | Individual pick task (product/location/quantity) |
| Parcel | fulfillment | Parcels | Transport container for packed items |
| ParcelItem | fulfillment | ParcelItems | Product packed into a parcel |
| Shipment | fulfillment | Shipments | Outbound dispatch record for a sales order |
| ShipmentLine | fulfillment | ShipmentLines | Product line within a shipment |
| ShipmentTrackingEntry | fulfillment | ShipmentTrackingEntries | Immutable shipment status update record |
| Carrier | fulfillment | Carriers | External transport provider |
| CarrierServiceLevel | fulfillment | CarrierServiceLevels | Service tier offered by a carrier |
| CustomerReturn | fulfillment | CustomerReturns | Inbound return from customer |
| CustomerReturnLine | fulfillment | CustomerReturnLines | Line item within a customer return |
| FulfillmentEvent | fulfillment | FulfillmentEvents | Immutable audit trail for fulfillment operations |

**Cross-context FKs (all plain INT, no EF navigation):**
- `CreatedByUserId`, `ConfirmedByUserId`, `DispatchedByUserId`, etc. → `auth.Users`
- `ProductId` → `inventory.Products`
- `WarehouseId` → `inventory.Warehouses`
- `CustomerId` → `customers.Customers`

## Purchasing Domain (`Warehouse.Purchasing.DBModel` — `PurchasingDbContext`)

| Entity | Schema | Table | Description |
|---|---|---|---|
| Supplier | purchasing | Suppliers | External vendor providing goods |
| SupplierCategory | purchasing | SupplierCategories | Supplier grouping |
| SupplierAddress / Phone / Email | purchasing | SupplierAddresses / Phones / Emails | Supplier contact records |
| PurchaseOrder | purchasing | PurchaseOrders | PO header with status machine (Draft → Confirmed → PartiallyReceived → Received → Closed) |
| PurchaseOrderLine | purchasing | PurchaseOrderLines | Line item (product/quantity/price) within a PO |
| GoodsReceipt | purchasing | GoodsReceipts | Receipt header against a PO with multi-step inspection workflow |
| GoodsReceiptLine | purchasing | GoodsReceiptLines | Received line with InspectionStatus (Pending/Accepted/Rejected) |
| SupplierReturn | purchasing | SupplierReturns | Return header (Draft → Confirmed → Shipped → Completed → Cancelled) |
| SupplierReturnLine | purchasing | SupplierReturnLines | Line item within a supplier return |
| PurchaseEvent | purchasing | PurchaseEvents | Immutable audit trail; consumed by EventLog |

**Cross-context FKs (plain INT):**
- `CreatedByUserId` etc. → `auth.Users`
- `ProductId` → `inventory.Products`
- `WarehouseId` → `inventory.Warehouses`
- Receiving inspection feeds `Inventory.StockMovement` via `GoodsReceiptCompletedEvent` (auto batch creation per SDD-INV-005)

## Production Domain (`Warehouse.Production.DBModel` — `ProductionDbContext`)

| Entity | Schema | Table | Description |
|---|---|---|---|
| ProductionOrder | production | ProductionOrders | Manufacturing order header (MO) with status machine (Draft → Released → InProgress → Completed → Closed → Cancelled) |
| ProductionOrderLine | production | ProductionOrderLines | Input (material) or Output (product) line within an MO; auto-populated from BOM |
| MaterialConsumption | production | MaterialConsumptions | Immutable record of raw material consumed; publishes `MaterialConsumedEvent` (Inventory consumer at CHG-FEAT-008 records the negative StockMovement) |
| ProductionOutput | production | ProductionOutputs | Immutable record of finished goods produced; publishes `ProductionOutputEvent` |
| WorkCenter | production | WorkCenters | Equipment hierarchy node (Site → WorkCenter); CRUD with reference-integrity guard |
| ProductionEvent | production | ProductionEvents | Immutable audit trail; consumed by EventLog |

**Cross-context FKs (plain INT, no EF navigation):**
- `CreatedByUserId` etc. → `auth.Users`
- `ParentProductId`, `WarehouseId`, `BatchId?`, `LocationId?` → `inventory.*`
- `BomId` → `inventory.BillOfMaterials` (consumer of the catalog per SDD-INV-001 §2.4)

## Quality Domain (`Warehouse.Quality.DBModel` — `QualityDbContext`)

| Entity | Schema | Table | Description |
|---|---|---|---|
| QualityTest | quality | QualityTests | Versioned test definition (Numeric/Boolean/Visual), Draft → Active → Retired |
| InspectionOrder | quality | InspectionOrders | Inspection order with status machine (Draft → InProgress → Completed → Closed → Cancelled); manual or consumer-driven via SourceEventId idempotency |
| InspectionLine | quality | InspectionLines | One inspection of a QualityTest against (ProductId, BatchId?, LocationId?) |
| TestExecution | quality | TestExecutions | Immutable execution record; auto-evaluates Passed/Failed/Inconclusive |
| QualityHold | quality | QualityHolds | Material status hold on (ProductId, BatchId, WarehouseId, LocationId?); filtered unique index on active tuple; PickListService blocks held products per CHG-FEAT-009 |
| ProductQualityTestRequirement | quality | ProductQualityTestRequirements | Per-product applicability binding linking a Product to a QualityTest with `RequiredOn` trigger scope (CHG-FEAT-010); filtered unique index on `(ProductId, QualityTestId) WHERE IsActive = 1` |
| QualityEvent | quality | QualityEvents | Immutable audit trail; consumed by EventLog |

**Cross-context FKs (plain INT, no EF navigation):**
- `CreatedByUserId` etc. → `auth.Users`
- `ProductId`, `BatchId?`, `WarehouseId`, `LocationId?` → `inventory.*`
- Cross-service reads via `IInventoryClient` (`GetProductByIdAsync` / `GetWarehouseByIdAsync` / `GetLocationByIdAsync` / `GetBatchByIdAsync`)

## EventLog Domain (`Warehouse.EventLog.DBModel` — `EventLogDbContext`, TPT inheritance)

| Entity | Schema | Table | Description |
|---|---|---|---|
| OperationsEvent (base) | eventlog | OperationsEvents | Base record with CorrelationId, EventType, OccurredAtUtc, JSON payload |
| AuthEvent | eventlog | AuthEvents | Auth-domain TPT child |
| CustomerEvent | eventlog | CustomerEvents | Customers-domain TPT child |
| InventoryEvent | eventlog | InventoryEvents | Inventory-domain TPT child |
| PurchaseEvent | eventlog | PurchaseEvents | Purchasing-domain TPT child |
| FulfillmentEvent | eventlog | FulfillmentEvents | Fulfillment-domain TPT child |
| ProductionEvent | eventlog | ProductionEvents | Production-domain TPT child |
| QualityEvent | eventlog | QualityEvents | Quality-domain TPT child |

Each domain publishes a `*EventOccurredEvent` over MassTransit; EventLog has one consumer per domain that persists into the matching TPT child. CHG-ENH-008's `InboundCorrelationFilter<T>` ensures downstream events from consumer scopes carry the inbound `CorrelationId`.
