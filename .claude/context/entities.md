# Domain Entities — Tables, Schemas, Cross-Context Rules

> Loaded on demand. Open this file when: adding a new entity, joining across schemas, or writing migrations.
> Cross-context FK rule: cross-DbContext FKs are plain INT columns — **no EF navigation properties**.

## Auth Domain (`Warehouse.Auth.DBModel` — `AuthDbContext`)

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
| Batch | inventory | Batches | Lot/batch with expiry tracking |
| InventoryAdjustment | inventory | InventoryAdjustments | Adjustment header with approval workflow |
| InventoryAdjustmentLine | inventory | InventoryAdjustmentLines | Adjustment line (product/location/quantity) |
| WarehouseTransfer | inventory | WarehouseTransfers | Inter-warehouse transfer header |
| WarehouseTransferLine | inventory | WarehouseTransferLines | Transfer line (product/quantity/locations) |
| StocktakeSession | inventory | StocktakeSessions | Physical count event |
| StocktakeCount | inventory | StocktakeCounts | Individual count entry per product/location |

**Cross-context FKs:** `CreatedByUserId` / `ModifiedByUserId` → `auth.Users`. Plain FK, no EF navigation.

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
