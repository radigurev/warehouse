# ISA-95 (IEC 62264) Standard Compliance — Full Reference

> Loaded on demand. CLAUDE.md §0.3 lists the 8 mandatory rules in summary form.
> Open this file when: classifying a new entity, mapping a new operation, designing ERP integration, or writing an SDD that needs ISA-95 references.

This project follows the **ISA-95 / IEC 62264** international standard for integrating enterprise and control systems. ISA-95 compliance is an **architectural policy** — all domain modeling, entity naming, operations design, and future feature planning MUST align with the ISA-95 object and activity models.

## ISA-95 Hierarchy Placement

| ISA-95 Level | Description | WMS Scope |
|---|---|---|
| **Level 4** | Business Planning & Logistics | ERP integration (future), customer orders, purchasing |
| **Level 3** | Manufacturing Operations Management | **This WMS** — Inventory Operations, Warehouse Execution |
| Level 2 | Monitoring & Supervisory Control | Barcode scanning, IoT sensors (future) |
| Level 1 | Sensing & Manipulation | Equipment controllers (out of scope) |
| Level 0 | Physical Process | Physical equipment (out of scope) |

This WMS primarily operates at **Level 3** (Operations Management) with Level 4 interfaces planned for ERP integration.

## ISA-95 Operations Domains

| ISA-95 Domain | Status | WMS Microservice | Scope |
|---|---|---|---|
| **Inventory Operations** | Active | `Warehouse.Inventory.API` | Material tracking, movements, adjustments, stocktaking, transfers |
| **Personnel & Authorization** | Active | `Warehouse.Auth.API` (`auth-service` repo) | Personnel, roles, qualifications, audit |
| **Business Partner Management** | Active | `Warehouse.Customers.API` | Customers, accounts, contacts |
| **Production Operations** | Active | `Warehouse.Production.API` | Production orders (manufacturing orders), material consumption, finished goods output, work centers, production event log |
| **Quality Operations** | Active | `Warehouse.Quality.API` | Quality test definitions, inspection orders, test executions, quality holds (publish-only v1), quality event log |
| **Procurement Operations** | Active | `Warehouse.Purchasing.API` | Purchase orders, inbound shipments, supplier management |
| **Fulfillment Operations** | Active | `Warehouse.Fulfillment.API` | Sales orders, picking, packing, outbound shipments |
| **Maintenance Operations** | Out of scope | — | Equipment maintenance |

## ISA-95 Object Model — Terminology Mapping

All entity naming and domain concepts follow the ISA-95 object model. This mapping is the **canonical reference** for how WMS entities relate to the standard.

### Material Model (ISA-95 Part 2, Section 7)

| ISA-95 Term | WMS Entity | DB Table | Notes |
|---|---|---|---|
| Material Definition | `Product` | `inventory.Products` | Master data defining what a material is |
| Material Class | `ProductCategory` | `inventory.ProductCategories` | Hierarchical classification of materials |
| Material Lot | `Batch` | `inventory.Batches` | Tracked quantity with shared properties (expiry, manufacturing date) |
| Material Sublot | — | — | Not yet implemented — subdivision of lots for finer traceability |
| Unit of Measure | `UnitOfMeasure` | `inventory.UnitsOfMeasure` | Standard measurement units (kg, pcs, L, etc.) |
| Bill of Material | `BillOfMaterials` | `inventory.BillOfMaterials` | Recipe/formula definition (parent product) |
| BOM Component | `BomLine` | `inventory.BomLines` | Component line within a BOM (child product + quantity) |
| Alternate Material | `ProductSubstitute` | `inventory.ProductSubstitutes` | Interchangeable material definition |
| Related Material | `ProductAccessory` | `inventory.ProductAccessories` | Associated/complementary material |
| — | `StockReservation` | `inventory.StockReservations` | WMS extension: part of a stock level held for one pick list line of a sales order |

### Equipment Model (ISA-95 Part 2, Section 5)

| ISA-95 Term | WMS Entity | DB Table | Notes |
|---|---|---|---|
| Enterprise | — | — | Organization level (implicit — single-tenant system) |
| Site | `WarehouseEntity` | `inventory.Warehouses` | Physical warehouse facility |
| Area | `Zone` | `inventory.Zones` | Functional subdivision within a site |
| Storage Zone | `Zone` | `inventory.Zones` | ISA-95 storage zone maps to WMS Zone |
| Storage Unit | `StorageLocation` | `inventory.StorageLocations` | Addressable position (Row, Shelf, Bin, Bulk) |
| Logistics Partner | `Carrier` | `fulfillment.Carriers` | External transport provider (ISA-95 Equipment Model extension) |
| Transport Capability | `CarrierServiceLevel` | `fulfillment.CarrierServiceLevels` | Service tier offered by a carrier (speed, rate) |
| Work Center | `WorkCenter` | `production.WorkCenters` | Production station / line / cell (belongs to a Warehouse Site) |
| Work Unit | — | — | Deferred to v2 — sub-unit of a Work Center (SDD-PROD-001 §1 "Out of scope") |

### Personnel Model (ISA-95 Part 2, Section 6)

| ISA-95 Term | WMS Entity | DB Table | Notes |
|---|---|---|---|
| Person | `User` | `auth.Users` | Individual operator/user identity |
| Personnel Class | `Role` | `auth.Roles` | Role-based classification of personnel |
| Qualification | `Permission` | `auth.Permissions` | Specific capability/authorization (resource:action) |
| Credential | `RefreshToken` | `auth.RefreshTokens` | Authentication credential |

### Operations Event Model

| ISA-95 Term | WMS Entity | DB Table | Notes |
|---|---|---|---|
| Operations Event | `UserActionLog` | `auth.UserActionLogs` | Immutable audit record of operations |
| Stock Event | `StockMovement` | `inventory.StockMovements` | Immutable record of material quantity change |
| Inventory Count | `StocktakeSession` | `inventory.StocktakeSessions` | Physical inventory count event |
| Count Record | `StocktakeCount` | `inventory.StocktakeCounts` | Individual product count entry |
| Fulfillment Request | `SalesOrder` | `fulfillment.SalesOrders` | Customer order requesting material shipment |
| Fulfillment Request Detail | `SalesOrderLine` | `fulfillment.SalesOrderLines` | Line item within a fulfillment request |
| Material Movement Request | `PickList` | `fulfillment.PickLists` | Outbound pick instruction for warehouse operators |
| Material Movement Detail | `PickListLine` | `fulfillment.PickListLines` | Individual pick task (product/location/quantity) |
| Handling Unit | `Parcel` | `fulfillment.Parcels` | Transport container for packed items |
| Packing Detail | `ParcelItem` | `fulfillment.ParcelItems` | Product packed into a handling unit |
| Material Shipment | `Shipment` | `fulfillment.Shipments` | Outbound dispatch record |
| Shipment Detail | `ShipmentLine` | `fulfillment.ShipmentLines` | Product line within a shipment |
| Shipment Tracking Record | `ShipmentTrackingEntry` | `fulfillment.ShipmentTrackingEntries` | Immutable status update for a shipment |
| Material Receipt (Return) | `CustomerReturn` | `fulfillment.CustomerReturns` | Inbound return from customer |
| Return Detail | `CustomerReturnLine` | `fulfillment.CustomerReturnLines` | Line item within a customer return |
| Fulfillment Event | `FulfillmentEvent` | `fulfillment.FulfillmentEvents` | Immutable audit record of fulfillment operations |
| Production Request (Operations Request) | `ProductionOrder` | `production.ProductionOrders` | Manufacturing order — request to produce a target product per a BOM (Part 3 §6.2) |
| Production Request Detail | `ProductionOrderLine` | `production.ProductionOrderLines` | Input (material requirement) or Output (product target) line within a production order (Part 2 §8.4) |
| Material Movement — Production Consumption | `MaterialConsumption` | `production.MaterialConsumptions` | Immutable record of raw material consumed against an order (publishes `MaterialConsumedEvent`) |
| Material Movement — Production Output | `ProductionOutput` | `production.ProductionOutputs` | Immutable record of finished goods produced (publishes `ProductionOutputEvent`) |
| Production Event | `ProductionEvent` | `production.ProductionEvents` | Immutable audit record of production operations (also published as `ProductionEventOccurredEvent` to EventLog) |
| Quality Test Definition | `QualityTest` | `quality.QualityTests` | Acceptance criteria + measurement-kind definition; Draft → Active → Retired (Part 3 §6.6) |
| Quality Test Request | `InspectionOrder` | `quality.InspectionOrders` | Inspection order — request to verify a material lot against one or more quality tests (Part 3 §6.6) |
| Quality Test Request Line | `InspectionLine` | `quality.InspectionLines` | One inspection of a single quality test against a `(ProductId, BatchId?, LocationId?)` sample within the order |
| Quality Test Result | `TestExecution` | `quality.TestExecutions` | Immutable append-only execution record; auto-evaluates Passed/Failed/Inconclusive against the test's acceptance criteria (Rule 10) |
| Material Status (Quality Hold) | `QualityHold` | `quality.QualityHolds` | Material disposition record — places a `(ProductId, BatchId, WarehouseId, LocationId?)` tuple on hold (Part 2 §7); Fulfillment pick-list generation respects active holds via CHG-FEAT-009 |
| Quality Test Applicability | `ProductQualityTestRequirement` | `quality.ProductQualityTestRequirements` | Per-product applicability binding (CHG-FEAT-010) — links a Quality Test Definition to a Material Definition with `RequiredOn` trigger scope (`GoodsReceipt` / `ProductionOutput` / `Both`); soft-deactivated only; audit trail in `QualityEvent` (Part 3 §6.6) |
| Quality Event | `QualityEvent` | `quality.QualityEvents` | Immutable audit record of quality operations (also published as `QualityEventOccurredEvent` to EventLog) |

## ISA-95 Operations Activity Model (Part 3)

This maps ISA-95 activity model functions to WMS implementation.

| ISA-95 Activity | WMS Concept | Controller / Service | Status |
|---|---|---|---|
| **Inventory Definition Management** | Product/Category/UOM CRUD | `ProductsController`, `ProductCategoriesController`, `UnitsOfMeasureController` | Implemented |
| **Material Inventory Tracking** | StockLevel per product/location/batch, StockReservation per pick list line | `StockLevelsController`, `InventoryStockEventsConsumer` | Implemented |
| **Inventory Counting** | StocktakeSession + StocktakeCount | `StocktakeSessionsController`, `StocktakeCountsController` | Implemented |
| **Inventory Adjustment** | Approval workflow (Pending → Approved → Applied) | `InventoryAdjustmentsController` | Implemented |
| **Material Movement** | Immutable StockMovement records with reason codes | `StockMovementsController` | Implemented |
| **Material Transfer** | Inter-site transfer (Draft → Completed) | `WarehouseTransfersController` | Implemented |
| **Material Receipt (Purchasing)** | Inbound goods receipt from supplier | `GoodsReceiptsController` | Implemented |
| **Fulfillment Request Management** | Sales order lifecycle (Draft → Confirmed → Shipped → Completed) | `SalesOrdersController` | Implemented |
| **Material Movement — Outbound (Pick)** | Pick list generation, line-by-line pick execution | `PickListsController` | Implemented |
| **Material Packing** | Parcel creation, item packing into handling units | `SalesOrdersController` (parcels sub-resource) | Implemented |
| **Material Shipment** | Dispatch from packed SO, shipment tracking with status history | `ShipmentsController` | Implemented |
| **Carrier / Transport Management** | Carrier CRUD, service level management | `CarriersController` | Implemented |
| **Material Receipt (Customer Return)** | Customer return lifecycle (Draft → Confirmed → Received → Closed) | `CustomerReturnsController` | Implemented |
| **Fulfillment Event Recording** | Immutable event log for all fulfillment state changes | `FulfillmentEventsController` | Implemented |
| **Material Storage** | Location assignment and management | `StorageLocationsController` | Implemented |
| **Production Resource Management — BOM** | BOM/recipe definition | `BillOfMaterialsController` | Catalog only (Inventory.API) |
| **Production Request Management** (Part 3 §6.2) | Manufacturing order lifecycle (Draft → Released → InProgress → Completed → Closed → Cancelled) | `ProductionOrdersController` | Implemented |
| **Production Dispatching** (Part 3 §6.4) | Release of a confirmed order to execution | `ProductionOrdersController` (`/release` endpoint) | Implemented |
| **Production Execution Management** (Part 3 §6.5) | Start/complete order, record consumption + output | `ProductionOrdersController` (`/start`, `/complete`), `MaterialConsumptionsController`, `ProductionOutputsController` | Implemented |
| **Production Performance Management** (Part 3 §6.6) | Cumulative ConsumedQuantity / ProducedQuantity rollups + completion event publishing | `ProductionOrdersController` + `MaterialConsumptionService` + `ProductionOutputService` | Implemented |
| **Production Tracking** (Part 3 §6.7) | Administrative close after completion | `ProductionOrdersController` (`/close` endpoint) | Implemented |
| **Production Resource Management — Equipment** | Work center CRUD (Equipment Definition Management, Part 2 §5.5) | `WorkCentersController` | Implemented |
| **Production Event Recording** | Immutable event log for production operations (publishes to EventLog) | `ProductionEventsController` | Implemented |
| **Production Scheduling** (Part 3 §6.3) | Sequencing and capacity planning of production orders | — | Deferred to v2 (SDD-PROD-001 §1 "Out of scope") |
| **Quality Test Definition Management** (Part 3 §6.6) | Test catalog with versioning + acceptance criteria (Numeric / Boolean / Visual) | `QualityTestsController` | Implemented |
| **Quality Test Request Management** (Part 3 §6.6) | Inspection order lifecycle (Draft → InProgress → Completed → Closed → Cancelled); manual + consumer-driven from `GoodsReceiptCompletedEvent` / `ProductionOutputEvent` | `InspectionOrdersController`, `GoodsReceiptCompletedEventConsumer`, `ProductionOutputInspectionConsumer` | Implemented |
| **Quality Test Execution** (Part 3 §6.6) | Immutable append-only test result with auto-evaluation against acceptance criteria | `TestExecutionsController` | Implemented |
| **Quality Disposition** (Part 3 §6.6) | Aggregate Passed / Failed / Inconclusive computed on `InspectionOrder.AggregateResult`; publishes `QualityInspectionCompletedEvent` + conditional `QualityInspectionFailedEvent` | `InspectionOrderService.CompleteAsync` | Implemented |
| **Material Status Management — Quality Hold** (Part 2 §7) | Place / release holds on `(ProductId, BatchId, WarehouseId, LocationId?)` tuple; publishes `QualityHoldPlacedEvent` / `QualityHoldReleasedEvent`; Fulfillment.PickListService blocks pick-list generation when product has active hold (CHG-FEAT-009) | `QualityHoldsController`, `PickListService` | Implemented |
| **Quality Event Recording** | Immutable event log for quality operations (publishes to EventLog) | `QualityEventsController` | Implemented |

## ISA-95 Information Exchange (Part 4 — Future)

When implementing ERP integration, the information exchange MUST follow ISA-95 Part 4 patterns:

| Exchange Type | Direction | Payload | Notes |
|---|---|---|---|
| Material Definition Download | ERP → WMS | Product master data | Sync material definitions from enterprise |
| Inventory Report | WMS → ERP | Stock levels by site/material | Periodic or on-demand inventory visibility |
| Material Movement Report | WMS → ERP | Movement transactions | Immutable event stream of stock changes |
| Production Order | ERP → WMS | Work order + BOM | Future: production execution |
| Shipment Request | ERP → WMS | Outbound order lines | Future: pick/pack/ship instructions |
| Receipt Confirmation | WMS → ERP | Inbound receipt details | Future: goods receipt posting |

The data format SHOULD follow B2MML (Business to Manufacturing Markup Language) or an equivalent JSON schema derived from ISA-95 object models.

## ISA-95 Compliance Policy Rules

These rules are **MANDATORY** for all new development:

1. **Entity Classification** — All new entities MUST be classified under an ISA-95 object model category (Material, Equipment, Personnel, or Operations Event). Add the mapping to the terminology table in this file.
2. **Activity Model Alignment** — All new operations/endpoints MUST be mapped to an ISA-95 activity model function. If no matching function exists, document the extension rationale.
3. **Spec References** — SDD specifications MUST reference the applicable ISA-95 part and section in their Context block (e.g., "Conforms to ISA-95 Part 2 Section 7 — Material Model").
4. **Equipment Hierarchy** — The ISA-95 hierarchy (Enterprise → Site → Area → Work Center) MUST be respected. Do not introduce equipment entities that violate this hierarchy.
5. **Material Traceability** — Material tracking MUST maintain the ISA-95 chain: Material Definition → Material Lot → Material Sublot. Do not bypass lot tracking for traceable materials.
6. **Movement Types** — Stock movements MUST use ISA-95 aligned reason codes: Receipt, Shipment, Transfer, Adjustment, Count Adjustment, Production Consumption, Production Output.
7. **Terminology Preference** — When naming new entities, properties, or API resources, PREFER ISA-95 terminology where it does not conflict with already-established WMS naming conventions. Existing entity names are grandfathered and do NOT need renaming.
8. **Domain Boundaries** — New microservices MUST align with an ISA-95 operations domain. Do not create services that span multiple operations domains.
9. **Information Exchange** — Future ERP/MES integration MUST follow ISA-95 Part 4 information exchange patterns. Do not design proprietary integration schemas without documenting the ISA-95 deviation.
10. **Immutable Events** — All operations that change material state (movements, adjustments, transfers, counts) MUST produce immutable event records, per ISA-95 operations event model.

## Movement Reason Code Extensions

The `StockMovementReason` enum uses ISA-95 standard terminology directly. Each value maps 1:1 to an ISA-95 base movement type, with additional business-specific codes that extend the standard.

| WMS Reason Code | ISA-95 Base Type | Rationale |
|---|---|---|
| `Receipt` | Receipt | Direct 1:1 mapping to ISA-95 base type (inbound) |
| `Shipment` | Shipment | Direct 1:1 mapping to ISA-95 base type (outbound) |
| `Adjustment` | Adjustment | Direct 1:1 mapping to ISA-95 base type |
| `Transfer` | Transfer | Direct 1:1 mapping to ISA-95 base type |
| `CustomerReturn` | Receipt | Goods returned by customer (inbound receipt) |
| `SupplierReturn` | Shipment | Goods returned to supplier (outbound shipment) |
| `ProductionConsumption` | Production Consumption | Direct 1:1 mapping to ISA-95 base type |
| `ProductionOutput` | Production Output | Direct 1:1 mapping to ISA-95 base type |
| `WriteOff` | Adjustment | Irreversible loss — damage, expiry, theft |
| `CountAdjustment` | Count Adjustment | Direct 1:1 mapping to ISA-95 base type |
| `Other` | *(escape hatch)* | Edge cases not covered by specific codes; SHOULD be avoided in favor of specific codes |

**Note:** `ReasonCode` is stored as `StockMovementReason` enum (C#) with EF Core value conversion to `nvarchar(50)` in the database. `ReferenceType` is stored as `StockMovementReferenceType?` enum with the same pattern.

**Rationale:** Using ISA-95 standard terminology directly ensures unambiguous mapping and eliminates translation layers. Extended codes (CustomerReturn, SupplierReturn, WriteOff) preserve full traceability to ISA-95 base types while enabling domain-specific filtering and dashboards.

## ISA-95 Compliance Checklist (New Features)

- [ ] New entity classified under ISA-95 object model (Material / Equipment / Personnel / Event)
- [ ] New operations mapped to ISA-95 activity model function
- [ ] SDD spec references applicable ISA-95 part/section
- [ ] Equipment hierarchy respected (Enterprise → Site → Area → Storage Unit)
- [ ] Material traceability chain maintained (Definition → Lot → Sublot)
- [ ] Stock movement reason codes align with ISA-95 movement types
- [ ] New microservice maps to a single ISA-95 operations domain
- [ ] Immutable event records produced for all state-changing operations
