# SDD-PROD-001 — Production Operations

> Status: Implemented
> Last updated: 2026-05-23
> Owner: TBD
> Category: Core
> Source of truth: Authoritative (this spec defines target behavior; the implementator MUST match it)

## 1. Context & Scope

This spec defines the Production Operations domain for the Warehouse system. It covers the production order (manufacturing order) lifecycle, recording material consumption against orders, recording finished-goods output, and the supporting work-center master data. The Production service is the third microservice to participate in inter-service messaging via MassTransit/RabbitMQ. It is a **consumer of the Inventory BOM catalog** (recipe definitions live in Inventory per `SDD-INV-001` §2.4) and a **publisher of material-movement events** that the existing `Inventory.StockMovementService` consumes to record immutable `StockMovement` rows with reason codes `ProductionConsumption` and `ProductionOutput` (both already defined per `SDD-INV-002` §2.2 and the ISA-95 reason-code table in `.claude/context/isa95.md`).

**ISA-95 Conformance:** Conforms to ISA-95 Part 3 — Production Operations Activity Model (Production Request, Production Schedule [stubbed], Production Performance, Material Movement: consumption and production output). The `WorkCenter` entity maps to ISA-95 Part 2 §5 — Equipment Model, level "Work Center" (between Area and Work Unit; Work Unit is intentionally out of scope for v1). The `ProductionOrder` entity maps to ISA-95 Operations Request (Production), the `ProductionEvent` entity maps to ISA-95 Operations Event, and material-movement publishing aligns with the ISA-95 Material Model: every state-changing operation produces immutable operations-event records per ISA-95 Rule 10.

**Service:** `Warehouse.Production.API`
**Schema:** `production`
**Port:** 5008
**DbContext:** `ProductionDbContext`
**Phase:** Microservices plan Phase 3 (see `source/MICROSERVICES-PLAN.md` §"Phase 3 — Production & Quality Operations")

### In scope (v1)

- Production order (manufacturing order, MO) CRUD with status machine: `Draft → Released → InProgress → Completed → Closed → Cancelled`.
- Production order lines (input materials + output products), auto-populated from a referenced `Inventory.BillOfMaterials` and mutable only while the order is `Draft`.
- Material consumption recording — publishes `MaterialConsumedEvent` so Inventory records `StockMovement` with reason `ProductionConsumption`.
- Finished-goods output recording — publishes `ProductionOutputEvent` so Inventory records `StockMovement` with reason `ProductionOutput`.
- Batch enforcement on output when the produced product's `Inventory.Product.RequiresBatchTracking = true` (per `SDD-INV-001` §V10 and `SDD-INV-002` §V8).
- Work-center CRUD (Site → Area → Work Center only). Soft delete via `IsActive`; hard delete blocked when referenced.
- Production-event history — immutable audit log persisted to `production.ProductionEvents` and republished as `ProductionEventOccurredEvent` for the EventLog service (mirrors `PurchaseEventOccurredEvent` per `SDD-EVTLOG-001` §2.2.2).
- Document number generation via `ISequenceGenerator` with a new dedicated sequence key (see §2.7 — `MO` for Manufacturing Order; avoids collision with the existing `PO` key used by purchase orders per `SDD-INFRA-003` §2.1).
- Correlation-ID propagation, ProblemDetails error responses, JWT/RBAC authorization, NLog structured logging — all per the cross-cutting rules in `CLAUDE.md` §0.3.

### Out of scope (deferred to future CHG specs)

- **Production time tracking / labor hours** per operation or work center (ISA-95 Operations Performance — Labor). Deferred — to be specified in a future `CHG-FEAT-*` once a time-tracking UI is scheduled.
- **Production scheduling and capacity planning** (sequencing, finite/infinite capacity, Gantt). Deferred to the planned `Warehouse.Planning.API` service (`MICROSERVICES-PLAN.md` Phase 3+).
- **Production cost calculation** (material cost + labor cost rollup, COGS). Deferred to Finance domain (Level 4).
- **Quality test integration** (in-process inspection, final inspection, holds). Deferred to `Warehouse.Quality.API` (Phase 3 sibling) — Production will gain quality hooks via a future CHG spec.
- **Rework loops** (re-issuing consumed materials, recording rework hours). Deferred.
- **Work-Unit hierarchy below Work Center** (individual machines, ISA-95 Part 2 §5 lowest level). The schema is shaped to allow extension (`WorkCenter.ParentWorkCenterId` is intentionally NOT introduced in v1 — Work Units will hang off a future `WorkUnits` table).
- **Outbox pattern for guaranteed event delivery.** Production follows the existing fire-and-forget try/catch publishing pattern (`CLAUDE.md` §4 "Known Deviations" item 4). Replacing with MassTransit transactional outbox is a system-wide concern, not a Production v1 concern.
- **Frontend SPA module.** A dedicated UI spec (`SDD-UI-006-production-spa`, not yet authored) will follow the same precedent as `SDD-UI-004` (Purchasing) and `SDD-UI-005` (Fulfillment). See §10 of this spec for the frontend scope sketch.

### Related specs (cross-references)

- `SDD-AUTH-001` — All endpoints require JWT authentication and permission-based authorization via `[RequirePermission("resource:action")]`.
- `SDD-INV-001` — `BillOfMaterials`/`BomLine` provide the recipe; `Product.RequiresBatchTracking` drives the batch-required rule on output.
- `SDD-INV-002` — `StockMovement` is the canonical material-movement record; this spec exercises reason codes `ProductionConsumption` and `ProductionOutput` (already defined). `Batch` references are used on output lines.
- `SDD-INV-003` — `Warehouse` is referenced by `WorkCenter.WarehouseId` (cross-schema, plain FK).
- `SDD-PURCH-001` — Sister service (inbound); the production-event log and `*EventOccurredEvent` publishing pattern mirrors Purchasing's `PurchaseEventService` / `PurchaseEventOccurredEvent`.
- `SDD-FULF-001` — Sister service (outbound); the schema-per-service convention, fire-and-forget MassTransit publishing, and detail-page UI pattern are mirrored here.
- `SDD-INFRA-001` — Correlation-ID propagation, `BaseApiController`, MassTransit registration, typed-HttpClient pattern (`IInventoryClient` extension — see §7.4).
- `SDD-INFRA-003` — Sequence generation; this spec adds the `MO` sequence key.
- `SDD-EVTLOG-001` — Centralized event logging; this spec adds `ProductionEventOccurredEvent` as a new event contract consumed by EventLog.
- `CHG-ENH-005` — Error-code constants in `Warehouse.Common/ErrorCodes/*.cs`; this spec adds `ProductionErrorCodes.cs`.
- `CHG-ENH-006` — Correlation-ID flow on every published event; every event contract introduced here MUST include `CorrelationId`.
- `CHG-ENH-007` — Cross-service validation via typed HttpClients; this spec extends `IInventoryClient` with `GetBomByIdAsync` (see §7.4).

---

## 2. Behavior

### 2.1 Production Order Lifecycle

#### 2.1.1 Create Production Order

- The system MUST support creating a production order with: a parent product ID (the finished good to be produced), a planned output quantity (decimal, > 0), a BOM ID (from `inventory.BillOfMaterials`), a work-center ID, a destination warehouse ID (where finished goods will be received), an optional planned start date, an optional planned end date, and optional notes.
- The system MUST auto-generate a unique production-order number following the format `MO-{YYYYMMDD}-{NNNN}` (e.g., `MO-20260522-0001`) via `ISequenceGenerator` using the new sequence key `MO` (see §7.5). The sequential counter resets daily.
- The system MUST set the initial status to `Draft`.
- The system MUST resolve the BOM via the cross-service `IInventoryClient.GetBomByIdAsync(int bomId, CancellationToken)` call (new method on the existing typed client per `CHG-ENH-007`; see §7.4). If Inventory returns 404 the operation MUST fail with HTTP 404 ProblemDetails using error code `BOM_NOT_FOUND`.
- The system MUST validate that the BOM's parent product matches the production order's parent product. A mismatch MUST fail with HTTP 400 ProblemDetails using error code `INVALID_BOM`.
- The system MUST auto-populate the production-order lines from the resolved BOM:
  - For each `BomLine`, create one `ProductionOrderLine` with `LineKind = Input`, `ProductId = BomLine.ChildProductId`, and `PlannedQuantity = BomLine.Quantity * (PlannedOutputQuantity / Bom.OutputQuantityPerBatch)`. If the BOM does not carry a base output quantity, the multiplier MUST default to `PlannedOutputQuantity` (1 batch).
  - Create exactly one `ProductionOrderLine` with `LineKind = Output`, `ProductId = ParentProductId`, and `PlannedQuantity = PlannedOutputQuantity`.
- The system MUST record `CreatedAtUtc` and `CreatedByUserId` on creation.
- The system MUST return the created production order with its generated ID, MO number, full line set, and status.

**Edge cases:**
- Creating a production order with a non-existent or inactive parent product (cross-service) MUST return HTTP 400 with code `INVALID_OUTPUT_PRODUCT`.
- Creating a production order with a non-existent BOM (Inventory returns 404) MUST return HTTP 404 with code `BOM_NOT_FOUND`.
- Creating a production order when the BOM's parent product does not match the request's parent product MUST return HTTP 400 with code `INVALID_BOM`.
- Creating a production order with a non-existent or inactive work center MUST return HTTP 400 with code `WORK_CENTER_NOT_FOUND`.
- Creating a production order with a non-existent or inactive warehouse (cross-service) MUST return HTTP 400 with code `INVALID_WAREHOUSE`.
- Creating a production order when `IInventoryClient` is unavailable (Polly circuit open) MUST surface HTTP 503 with code `SERVICE_UNAVAILABLE` (per `CHG-ENH-007` cross-service error policy).

#### 2.1.2 Update Production Order Header

- The system MUST support updating the planned output quantity, planned start date, planned end date, work-center ID, destination warehouse ID, and notes.
- Header updates MUST be permitted only while the production order is in `Draft` status. Attempting to update a non-`Draft` order MUST return HTTP 409 with code `MO_NOT_EDITABLE`.
- When the planned output quantity changes, the system MUST recalculate the planned quantity on every `Input` and `Output` line in proportion to the new output quantity. Rescaling rounds to 4 decimal places (`decimal.Round(qty, 4)`).
- When `DestinationWarehouseId` changes, the system MUST re-validate the new warehouse via `IInventoryClient.GetWarehouseByIdAsync` (same rule as V4 on Create).
- When `WorkCenterId` changes, the system MUST re-validate that the new work center exists and `IsActive = true` (same rule as V5 on Create).
- The system MUST update `ModifiedAtUtc` and `ModifiedByUserId` on every update.

#### 2.1.3 Update / Add / Remove Lines (Draft only)

- The system MUST permit adding additional `Input` lines beyond what the BOM auto-populated (manual recipe extension) only while `Draft`.
- The system MUST permit updating a line's planned quantity and notes only while `Draft`.
- The system MUST permit removing an `Input` line only while `Draft`.
- The system MUST prevent removing the sole `Output` line; this MUST return HTTP 409 with code `MO_MUST_HAVE_OUTPUT_LINES`.
- Attempting any line modification on a non-`Draft` order MUST return HTTP 409 with code `MO_NOT_EDITABLE`.

#### 2.1.4 Get Production Order

- The system MUST support retrieving a single production order by ID, including: header fields, all input lines with planned and consumed totals, all output lines with planned and produced totals, work-center summary, and references to all `MaterialConsumption` and `ProductionOutput` records linked to the order.
- A non-existent or hard-deleted production order MUST return HTTP 404 with code `MO_NOT_FOUND`.

#### 2.1.5 Search Production Orders

- The system MUST support paginated listing of production orders with configurable page size and page number.
- The system MUST support filtering by: status, MO number (exact or starts-with), parent product ID, work-center ID, destination warehouse ID, and created-date range.
- The system MUST support sorting by MO number, created date, planned start date, and status.
- The system MUST default to sorting by created date descending (newest first).

#### 2.1.6 Production Order Status Machine

The status machine defines the following valid transitions:

| From | To | Trigger | Rules |
|---|---|---|---|
| `Draft` | `Released` | Manual release action (`POST /api/v1/production-orders/{id}/release`) | Order must have ≥ 1 `Input` line and exactly 1 `Output` line |
| `Draft` | `Cancelled` | Manual cancel action | No consumption or output recorded against the order |
| `Released` | `InProgress` | Manual start action (`POST /api/v1/production-orders/{id}/start`) | — |
| `Released` | `Cancelled` | Manual cancel action | No consumption or output recorded against the order |
| `InProgress` | `Completed` | Manual complete action (`POST /api/v1/production-orders/{id}/complete`) | Sum of recorded output ≥ planned output; sum of recorded consumption ≥ 0 (zero is permitted — see §2.4 for short-consumption) |
| `Completed` | `Closed` | Manual close action | Administrative close after Quality and reporting are done |

- The system MUST enforce these transitions. Any invalid transition MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION` and a `detail` message of the form `"Cannot transition production order from {from} to {to}."`.
- The system MUST record `ModifiedAtUtc` and `ModifiedByUserId` on every status change.
- The system MUST record `ReleasedAtUtc` / `ReleasedByUserId`, `StartedAtUtc` / `StartedByUserId`, `CompletedAtUtc` / `CompletedByUserId`, `ClosedAtUtc` / `ClosedByUserId`, and `CancelledAtUtc` / `CancelledByUserId` on the corresponding transitions.
- The system MUST persist a `ProductionEvent` row with `EventType` = `ProductionOrderCreated`, `ProductionOrderReleased`, `ProductionOrderStarted`, `ProductionOrderCompleted`, `ProductionOrderClosed`, or `ProductionOrderCancelled` on every transition, and MUST publish a `ProductionEventOccurredEvent` per §2.6.
- Cancellation of an order that has any `MaterialConsumption` or `ProductionOutput` records MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION` (with `detail` clarifying the cause). The cancel path SHOULD NOT attempt to reverse stock movements — reversal is an inventory-adjustment concern.
- Releasing an order with zero `Input` lines MUST return HTTP 409 with code `MO_MUST_HAVE_INPUT_LINES`.
- Releasing an order without exactly one `Output` line MUST return HTTP 409 with code `MO_MUST_HAVE_OUTPUT_LINES`.
- Re-completing an already-completed order MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION`.

**Edge cases:**
- Starting an order that is in `Draft` (skipping `Released`) MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION`.
- Cancelling a `Completed` or `Closed` order MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION`.

### 2.2 Idempotency

- Every state-changing endpoint MUST be safe under retry. The status machine itself enforces this: a retried `release` against an order already in `Released` MUST return HTTP 409 with `INVALID_MO_STATUS_TRANSITION` rather than re-emitting events. The system MUST NOT introduce additional idempotency-key infrastructure in v1.
- `MaterialConsumption` and `ProductionOutput` records have surrogate primary keys generated server-side; clients MUST NOT supply them. A duplicate POST to the consumption/output endpoints MUST be treated as a new record (the controller relies on the user to deduplicate).

### 2.3 Work Centers

#### 2.3.1 Create Work Center

- The system MUST support creating a work center with: code, name, warehouse ID (cross-service, `inventory.Warehouses`), optional description, optional capacity-per-hour (decimal, ≥ 0), and optional notes.
- The system MUST enforce unique work-center codes across all work centers (including soft-deactivated).
- The system MUST validate the warehouse ID against the Inventory service via `IInventoryClient.GetWarehouseByIdAsync` (existing method, `CHG-ENH-007`). A 404 from Inventory MUST surface HTTP 400 with code `INVALID_WAREHOUSE`.
- The system MUST set `IsActive = true` by default.
- The system MUST record `CreatedAtUtc` and `CreatedByUserId` on creation.

**Edge cases:**
- Creating a work center with a duplicate code MUST return HTTP 409 with code `DUPLICATE_WORK_CENTER_CODE`.

#### 2.3.2 Update Work Center

- The system MUST support updating: name, description, warehouse ID, capacity-per-hour, and notes.
- The system MUST NOT allow changing the work-center code after creation.
- The system MUST update `ModifiedAtUtc` and `ModifiedByUserId` on every update.

#### 2.3.3 Deactivate / Delete Work Center

- The system MUST support deactivation via `IsActive = false` (soft delete). A separate hard-delete endpoint MUST be exposed but MUST be blocked when any production order references the work center; this MUST return HTTP 409 with code `WORK_CENTER_IN_USE` and include the count of referencing orders in the `detail` string.
- Deactivating a work center that is referenced by an order in `Released` or `InProgress` status SHOULD return HTTP 409 with code `WORK_CENTER_IN_USE`.

#### 2.3.4 Get / List Work Centers

- The system MUST support retrieving a single work center by ID; non-existent or hard-deleted IDs MUST return HTTP 404 with code `WORK_CENTER_NOT_FOUND`.
- The system MUST support paginated listing with filters by name (contains), code (exact or starts-with), warehouse ID, and active status. The system MUST default to sorting by name ascending.

### 2.4 Material Consumption

#### 2.4.1 Record Material Consumption

- The system MUST support recording the consumption of an input material against a production order via `POST /api/v1/production-orders/{id}/consumption`.
- The production order MUST be in `Released` or `InProgress` status. Recording against any other status MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION` (with `detail` clarifying the cause).
- Each consumption record MUST specify: production order ID, production-order-line ID (must be an `Input` line on the same order), warehouse ID (where the stock is consumed from — defaults to the parent order's warehouse if omitted), optional location ID, quantity (decimal, > 0), optional batch ID (required if the input product's `RequiresBatchTracking = true` per `SDD-INV-001` §V10 and `SDD-INV-002` §V8), and optional notes.
- The system MUST validate that the referenced line's `ProductId` matches the consumed product; mismatches MUST return HTTP 400 with code `INVALID_INPUT_PRODUCT`.
- The system MUST validate that sufficient available stock exists at the (warehouse, product) pair via `IInventoryClient.GetAvailableStockAsync(warehouseId, productId, ct)` (existing method, `CHG-ENH-007`). Insufficient stock MUST return HTTP 409 with code `INSUFFICIENT_INPUT_STOCK`. If the input product `RequiresBatchTracking = true` and no `BatchId` is supplied, the system MUST return HTTP 400 with code `BATCH_REQUIRED`.
- On success, the system MUST persist the `MaterialConsumption` row, transition the order to `InProgress` if it was `Released` (and record `StartedAtUtc` / `StartedByUserId`), and publish a `MaterialConsumedEvent` via MassTransit (fire-and-forget try/catch).
- The published event MUST carry the ambient `CorrelationId` (see §7.3). The Inventory service consumes the event and creates an immutable `StockMovement` with reason code `ProductionConsumption`, reference type `ProductionOrder`, reference ID = MO ID, and a negative quantity. Inventory MUST also decrement the corresponding `StockLevel.QuantityOnHand`.
- The Inventory-side consumer mechanics (idempotency via `SourceEventId`, retry-throw on service failure, malformed-event handling) are documented in `CHG-FEAT-008` and `SDD-INV-002` §2.5.
- The system MUST record `ConsumedAtUtc` and `ConsumedByUserId` on the consumption row.
- The system MUST persist a `ProductionEvent` row with `EventType = MaterialConsumed` and publish a `ProductionEventOccurredEvent` per §2.6.

**Edge cases:**
- Recording consumption with quantity ≤ 0 MUST return HTTP 400 with code `INVALID_QUANTITY` (cross-cutting validation).
- Recording consumption for a line that is `Output` (not `Input`) MUST return HTTP 400 with code `INVALID_INPUT_PRODUCT`.
- Inventory unavailability (Polly circuit open) during the stock check MUST return HTTP 503 with code `SERVICE_UNAVAILABLE`.

### 2.5 Production Output (Finished-Goods Recording)

#### 2.5.1 Record Production Output

- The system MUST support recording finished-goods output against a production order via `POST /api/v1/production-orders/{id}/output`.
- The production order MUST be in `InProgress` status. Recording against any other status MUST return HTTP 409 with code `INVALID_MO_STATUS_TRANSITION`.
- Each output record MUST specify: production order ID, production-order-line ID (must be the `Output` line on the same order), warehouse ID (destination — defaults to the parent order's warehouse if omitted), optional location ID, quantity (decimal, > 0), optional batch ID (required if the output product's `RequiresBatchTracking = true`), and optional notes.
- The system MUST validate that the referenced line's `ProductId` matches the produced product; mismatches MUST return HTTP 400 with code `INVALID_OUTPUT_PRODUCT`.
- If the output product's `RequiresBatchTracking = true` and no `BatchId` is supplied, the system MUST return HTTP 400 with code `BATCH_REQUIRED`.
- On success, the system MUST persist the `ProductionOutput` row and publish a `ProductionOutputEvent` via MassTransit (fire-and-forget try/catch).
- The published event MUST carry the ambient `CorrelationId`. The Inventory service consumes it and creates an immutable `StockMovement` with reason `ProductionOutput`, reference type `ProductionOrder`, reference ID = MO ID, and a positive quantity. Inventory MUST also increment the corresponding `StockLevel.QuantityOnHand`.
- The Inventory-side consumer mechanics (idempotency via `SourceEventId`, retry-throw on service failure, malformed-event handling) are documented in `CHG-FEAT-008` and `SDD-INV-002` §2.5.
- The system MUST record `ProducedAtUtc` and `ProducedByUserId` on the output row.
- The system MUST persist a `ProductionEvent` row with `EventType = ProductionOutputRecorded` and publish a `ProductionEventOccurredEvent` per §2.6.

**Edge cases:**
- Recording output with quantity ≤ 0 MUST return HTTP 400 with code `INVALID_QUANTITY`.
- Recording output against an `Input` line MUST return HTTP 400 with code `INVALID_OUTPUT_PRODUCT`.
- Recording output that brings cumulative produced quantity above the planned output by more than 0% (no tolerance in v1) MUST be permitted (over-production is recorded as-is) but SHOULD be flagged in a future quality CHG; the spec does NOT reject it today.

### 2.6 Production Event History

- The system MUST persist every operation that produces a material-state change or a lifecycle transition to `production.ProductionEvents` as an immutable row with: `EventType`, `EntityType` (`ProductionOrder`, `MaterialConsumption`, `ProductionOutput`, `WorkCenter`), `EntityId`, `UserId`, `OccurredAtUtc`, JSON `Payload`, denormalized `MoNumber` (when applicable), and the ambient `CorrelationId`. Draft-only header / line edits (which cannot change material state) are excluded and tracked via `ModifiedAtUtc` / `ModifiedByUserId` audit columns only.
- Event types MUST include: `ProductionOrderCreated`, `ProductionOrderReleased`, `ProductionOrderStarted`, `ProductionOrderCompleted`, `ProductionOrderClosed`, `ProductionOrderCancelled`, `MaterialConsumed`, `ProductionOutputRecorded`, `WorkCenterCreated`, `WorkCenterUpdated`, `WorkCenterDeactivated`, `WorkCenterDeleted`.
- The system MUST support paginated querying of production events with filtering by event type, entity type, entity ID, user ID, MO number, and date range. The system MUST default to sorting by `OccurredAtUtc` descending.
- The system MUST publish a `ProductionEventOccurredEvent` via `IPublishEndpoint` (MassTransit) after every successful `ProductionEvent` insert. This event is consumed by the EventLog service (`SDD-EVTLOG-001`).

### 2.7 Inter-Service Event Contracts (MassTransit)

Event contracts MUST live in `src/Warehouse.ServiceModel/Events/` as `sealed record` types with `required` properties and a nullable `CorrelationId` (string) per the project-wide pattern (`SDD-INFRA-001` §2.5, `CHG-ENH-006`).

#### 2.7.1 MaterialConsumedEvent

- Published when material consumption is successfully recorded.
- Naming: `Production.MaterialConsumption.Recorded`.
- Contract:
  - `ProductionOrderId` (int)
  - `ProductionOrderNumber` (string)
  - `MaterialConsumptionId` (int)
  - `ProductId` (int)
  - `WarehouseId` (int)
  - `LocationId` (int?)
  - `Quantity` (decimal, > 0 — Inventory negates it when writing the StockMovement)
  - `BatchId` (int?)
  - `ConsumedByUserId` (int)
  - `ConsumedAtUtc` (DateTime)
  - `CorrelationId` (string?)

#### 2.7.2 ProductionOutputEvent

- Published when finished-goods output is successfully recorded.
- Naming: `Production.ProductionOutput.Recorded`.
- Contract:
  - `ProductionOrderId` (int)
  - `ProductionOrderNumber` (string)
  - `ProductionOutputId` (int)
  - `ProductId` (int)
  - `WarehouseId` (int)
  - `LocationId` (int?)
  - `Quantity` (decimal, > 0)
  - `BatchId` (int?)
  - `ProducedByUserId` (int)
  - `ProducedAtUtc` (DateTime)
  - `CorrelationId` (string?)

#### 2.7.3 ProductionOrderCompletedEvent

- Published when a production order transitions to `Completed`. This is a notification event (no Inventory side-effect) but is included so future Quality / Planning services can react.
- Naming: `Production.ProductionOrder.Completed`.
- Contract:
  - `ProductionOrderId` (int)
  - `ProductionOrderNumber` (string)
  - `ParentProductId` (int)
  - `PlannedOutputQuantity` (decimal)
  - `ActualOutputQuantity` (decimal)
  - `CompletedByUserId` (int)
  - `CompletedAtUtc` (DateTime)
  - `CorrelationId` (string?)

#### 2.7.4 ProductionEventOccurredEvent

- Published after every `ProductionEvent` insert. Mirrors `PurchaseEventOccurredEvent` (per `SDD-EVTLOG-001` §2.2.2) for centralized event logging.
- Naming: `Production.ProductionEvent.Occurred`.
- Contract:
  - `EventType` (string)
  - `EntityType` (string)
  - `EntityId` (int)
  - `UserId` (int)
  - `OccurredAtUtc` (DateTime)
  - `Payload` (string?, JSON)
  - `MoNumber` (string?) — denormalized for fast display in EventLog UI
  - `WorkCenterName` (string?) — denormalized
  - `CorrelationId` (string?)

All four events MUST set `CorrelationId` from the ambient `ICorrelationIdAccessor` before publish. Publishing MUST be fire-and-forget wrapped in try/catch with the exception logged via NLog structured templates; a publish failure MUST NOT roll back the database transaction (per `CLAUDE.md` §4 item 4).

---

## 3. Validation Rules

### 3.1 Production Order (header)

| # | Field | Rule | Error Code |
|---|---|---|---|
| V1 | ParentProductId | Required. Must reference an existing, non-deleted product (cross-service: Inventory). | `INVALID_OUTPUT_PRODUCT` |
| V2 | BomId | Required. Must reference an existing BOM whose parent product matches `ParentProductId`. | `BOM_NOT_FOUND` / `INVALID_BOM` |
| V3 | PlannedOutputQuantity | Required. Must be > 0. | `INVALID_QUANTITY` |
| V4 | WorkCenterId | Required. Must reference an existing, active work center. | `WORK_CENTER_NOT_FOUND` |
| V5 | DestinationWarehouseId | Required. Must reference an existing, active warehouse (cross-service: Inventory). | `INVALID_WAREHOUSE` |
| V6 | PlannedStartDate | Optional. Must be today or a future date when provided on create. | `INVALID_DATE` |
| V7 | PlannedEndDate | Optional. Must be ≥ `PlannedStartDate` when both are provided. | `INVALID_DATE` |
| V8 | Notes | Optional. Max 2000 characters. | `INVALID_NOTES` |
| V9 | MoNumber | Auto-generated. Must be unique. | `DUPLICATE_MO_NUMBER` (internal — should not occur in normal operation) |

### 3.2 Production Order Line

| # | Field | Rule | Error Code |
|---|---|---|---|
| V10 | LineKind | Required. One of: `Input`, `Output`. | `INVALID_LINE_KIND` |
| V11 | ProductId | Required. Must reference an existing product (cross-service: Inventory). | `INVALID_INPUT_PRODUCT` (Input) / `INVALID_OUTPUT_PRODUCT` (Output) |
| V12 | PlannedQuantity | Required. Must be > 0. | `INVALID_QUANTITY` |
| V13 | (cross-field) ProductId + LineKind | At most one `Output` line per production order. | `MO_MUST_HAVE_OUTPUT_LINES` |
| V14 | (cross-field) ProductId | Must be unique per `(LineKind, ProductId)` within the same order. | `DUPLICATE_MO_LINE` |
| V15 | Notes | Optional. Max 500 characters. | `INVALID_LINE_NOTES` |

### 3.3 Work Center

| # | Field | Rule | Error Code |
|---|---|---|---|
| V16 | Code | Required. 1–20 characters. Alphanumeric + hyphens. Unique across all work centers. | `INVALID_WORK_CENTER_CODE` / `DUPLICATE_WORK_CENTER_CODE` |
| V17 | Name | Required. 1–200 characters. | `INVALID_WORK_CENTER_NAME` |
| V18 | WarehouseId | Required. Must reference an existing, active warehouse. | `INVALID_WAREHOUSE` |
| V19 | Description | Optional. Max 1000 characters. | `INVALID_DESCRIPTION` |
| V20 | CapacityPerHour | Optional. Must be ≥ 0 when provided. | `INVALID_CAPACITY` |
| V21 | Notes | Optional. Max 2000 characters. | `INVALID_NOTES` |

### 3.4 Material Consumption

| # | Field | Rule | Error Code |
|---|---|---|---|
| V22 | ProductionOrderId | Required. Must reference an existing MO in `Released` or `InProgress` status. | `MO_NOT_FOUND` / `INVALID_MO_STATUS_TRANSITION` |
| V23 | ProductionOrderLineId | Required. Must reference an `Input` line on the same MO. | `INVALID_INPUT_PRODUCT` |
| V24 | WarehouseId | Optional on the request (defaults to MO's destination warehouse). Must reference an existing, active warehouse. | `INVALID_WAREHOUSE` |
| V25 | LocationId | Optional. Must reference an existing location within the warehouse when provided. | `INVALID_LOCATION` |
| V26 | Quantity | Required. Must be > 0. | `INVALID_QUANTITY` |
| V27 | BatchId | Required when the input product's `RequiresBatchTracking = true`. Must reference an active batch of the input product. | `BATCH_REQUIRED` |
| V28 | Notes | Optional. Max 500 characters. | `INVALID_LINE_NOTES` |
| V29 | (cross-field) Available stock | At time of recording, `IInventoryClient.GetAvailableStockAsync` MUST return `TotalAvailableQuantity ≥ Quantity`. | `INSUFFICIENT_INPUT_STOCK` |

### 3.5 Production Output

| # | Field | Rule | Error Code |
|---|---|---|---|
| V30 | ProductionOrderId | Required. Must reference an existing MO in `InProgress` status. | `MO_NOT_FOUND` / `INVALID_MO_STATUS_TRANSITION` |
| V31 | ProductionOrderLineId | Required. Must reference the `Output` line on the same MO. | `INVALID_OUTPUT_PRODUCT` |
| V32 | WarehouseId | Optional on the request (defaults to MO's destination warehouse). Must reference an existing, active warehouse. | `INVALID_WAREHOUSE` |
| V33 | LocationId | Optional. Must reference an existing location within the warehouse when provided. | `INVALID_LOCATION` |
| V34 | Quantity | Required. Must be > 0. | `INVALID_QUANTITY` |
| V35 | BatchId | Required when the output product's `RequiresBatchTracking = true`. Must reference an active batch of the output product. | `BATCH_REQUIRED` |
| V36 | Notes | Optional. Max 500 characters. | `INVALID_LINE_NOTES` |

### 3.6 State-Based Rules (cross-cutting)

| # | Rule | Error Code |
|---|---|---|
| V37 | Header / line modifications are permitted only when MO status = `Draft`. | `MO_NOT_EDITABLE` |
| V38 | Status transitions follow the matrix in §2.1.6. | `INVALID_MO_STATUS_TRANSITION` |
| V39 | An MO must have ≥ 1 `Input` line before releasing. | `MO_MUST_HAVE_INPUT_LINES` |
| V40 | An MO must have exactly 1 `Output` line at all times. | `MO_MUST_HAVE_OUTPUT_LINES` |
| V41 | An MO with any `MaterialConsumption` or `ProductionOutput` cannot be cancelled. | `INVALID_MO_STATUS_TRANSITION` |
| V42 | A work center cannot be hard-deleted while referenced by any MO. | `WORK_CENTER_IN_USE` |

---

## 4. Error Rules

All error responses MUST use ProblemDetails (RFC 7807) with `title` = machine code (SCREAMING_SNAKE_CASE), `detail` = developer English, `type` = `https://warehouse.local/errors/{code}`. Validation responses MUST use the customized FluentValidation factory (error codes in the `errors` dictionary, per `CHG-ENH-005`).

| # | Condition | HTTP Status | Error Code | Message (detail) |
|---|---|---|---|---|
| **Production Order errors** | | | | |
| E1 | Production order not found | 404 | `MO_NOT_FOUND` | Production order not found. |
| E2 | MO not editable (not Draft) | 409 | `MO_NOT_EDITABLE` | Production order can only be edited in Draft status. |
| E3 | Invalid MO status transition | 409 | `INVALID_MO_STATUS_TRANSITION` | Cannot transition production order from {from} to {to}. |
| E4 | MO must have input lines (for release) | 409 | `MO_MUST_HAVE_INPUT_LINES` | Production order must have at least one input line before release. |
| E5 | MO must have exactly one output line | 409 | `MO_MUST_HAVE_OUTPUT_LINES` | Production order must have exactly one output line. |
| **Work Center errors** | | | | |
| E6 | Work center not found | 404 | `WORK_CENTER_NOT_FOUND` | Work center not found. |
| E7 | Duplicate work-center code | 409 | `DUPLICATE_WORK_CENTER_CODE` | A work center with this code already exists. |
| E8 | Work center in use | 409 | `WORK_CENTER_IN_USE` | Cannot delete or deactivate work center — {count} production order(s) reference it. |
| **BOM / cross-service** | | | | |
| E9 | BOM not found (Inventory 404) | 404 | `BOM_NOT_FOUND` | Bill of materials not found. |
| E10 | BOM parent product mismatch | 400 | `INVALID_BOM` | The BOM's parent product does not match the production order's parent product. |
| **Line / product / stock** | | | | |
| E11 | Invalid input product reference | 400 | `INVALID_INPUT_PRODUCT` | The specified input product or line is invalid for this production order. |
| E12 | Invalid output product reference | 400 | `INVALID_OUTPUT_PRODUCT` | The specified output product or line is invalid for this production order. |
| E13 | Insufficient input stock | 409 | `INSUFFICIENT_INPUT_STOCK` | Insufficient stock for product {productId} at warehouse {warehouseId}: requested {requested}, available {available}. |
| E14 | Batch required | 400 | `BATCH_REQUIRED` | A batch ID is required for products with batch tracking enabled. |
| **Cross-service generic** | | | | |
| E15 | Invalid warehouse reference (Inventory 404) | 400 | `INVALID_WAREHOUSE` | The specified warehouse does not exist or is inactive. |
| E16 | Invalid location reference | 400 | `INVALID_LOCATION` | The specified location does not exist or does not belong to the warehouse. |
| E17 | Invalid quantity (≤ 0) | 400 | `INVALID_QUANTITY` | Quantity must be greater than zero. |
| E18 | Inventory service unavailable (Polly circuit open) | 503 | `SERVICE_UNAVAILABLE` | The Inventory service is temporarily unavailable. Please retry. |
| **Common** | | | | |
| E19 | Validation failure (field-level) | 400 | `VALIDATION_ERROR` | One or more fields are invalid. (ProblemDetails with field errors, error codes in `errors` dictionary) |
| E20 | Insufficient permissions | 403 | `FORBIDDEN` | You do not have permission to perform this action. |
| E21 | Unauthenticated | 401 | `UNAUTHORIZED` | Authentication is required. |

ProblemDetails envelope:

```json
{
  "type": "https://warehouse.local/errors/{error-code}",
  "title": "{ERROR_CODE}",
  "status": 409,
  "detail": "Human-readable description.",
  "instance": "/api/v1/production-orders/{id}",
  "errors": {}
}
```

---

## 5. Versioning Notes

- **v1 — Initial specification (2026-05-22)**
  - Production order lifecycle with status machine (Draft → Released → InProgress → Completed → Closed → Cancelled)
  - Production order lines (Input + single Output) auto-populated from a referenced Inventory BOM
  - Material consumption recording with cross-service stock-availability check and `MaterialConsumedEvent` publishing
  - Finished-goods output recording with batch enforcement and `ProductionOutputEvent` publishing
  - Work-center CRUD with soft delete and reference-integrity guard
  - Immutable `ProductionEvents` audit log with `ProductionEventOccurredEvent` publishing for EventLog
  - New `MO` sequence key in `SDD-INFRA-003` (format `MO-{YYYYMMDD}-{NNNN}`, daily reset, 4-digit padding)
  - New `IInventoryClient.GetBomByIdAsync` method (reflective update to `SDD-INFRA-001` / `CHG-ENH-007`)
  - New `Warehouse.Common/ErrorCodes/ProductionErrorCodes.cs` constants
  - ProblemDetails error responses, JWT/RBAC authorization, correlation-ID propagation on every published event

Breaking-change policy going forward: any change that removes or renames an event field, removes an MO status, or breaks the line-kind invariant is **breaking** and MUST bump to `v2` with a migration note. Adding new optional fields to events, new optional query parameters, or new error codes is **non-breaking** within `v1`.

---

## 6. Test Plan

Every MUST and SHOULD rule above maps to at least one test below. Tests MUST reference this spec via `[Category("SDD-PROD-001")]`.

### 6.1 Unit Tests — `ProductionOrderServiceTests`

- `CreateAsync_ValidRequest_ReturnsCreatedOrder` [Unit]
- `CreateAsync_GeneratesMoNumber` [Unit]
- `CreateAsync_AutoPopulatesLinesFromBom` [Unit]
- `CreateAsync_ReturnsBomNotFound_WhenInventoryClient404` [Unit]
- `CreateAsync_ReturnsInvalidBom_WhenBomParentDoesNotMatchRequest` [Unit]
- `CreateAsync_ReturnsInvalidWarehouse_WhenInventoryClient404OnWarehouse` [Unit]
- `CreateAsync_ReturnsWorkCenterNotFound_WhenWorkCenterMissingOrInactive` [Unit]
- `CreateAsync_ReturnsInvalidOutputProduct_WhenParentProductInactive` [Unit]
- `CreateAsync_ReturnsServiceUnavailable_WhenInventoryClientCircuitOpen` [Unit]
- `UpdateHeaderAsync_DraftOrder_RecalculatesLineQuantities` [Unit]
- `UpdateHeaderAsync_NonDraftOrder_ReturnsMoNotEditable` [Unit]
- `AddLineAsync_DraftOrder_AddsInputLine` [Unit]
- `AddLineAsync_DuplicateInputProduct_ReturnsDuplicateMoLine` [Unit]
- `AddLineAsync_NonDraftOrder_ReturnsMoNotEditable` [Unit]
- `RemoveLineAsync_OutputLine_ReturnsMoMustHaveOutputLines` [Unit]
- `RemoveLineAsync_InputLineOnDraftOrder_RemovesSuccessfully` [Unit]
- `GetByIdAsync_ExistingOrder_ReturnsOrderWithLinesAndProgress` [Unit]
- `GetByIdAsync_NonExistent_ReturnsMoNotFound` [Unit]
- `SearchAsync_WithFilters_ReturnsFilteredResults` [Unit]
- `SearchAsync_DefaultSort_SortsByCreatedDateDescending` [Unit]

### 6.2 Unit Tests — `ProductionOrderStatusTests` (state machine — one per legal transition + one per illegal)

- `ReleaseAsync_DraftOrderWithInputAndOutputLines_TransitionsToReleased` [Unit]
- `ReleaseAsync_DraftOrderWithoutInputLines_ReturnsMoMustHaveInputLines` [Unit]
- `ReleaseAsync_DraftOrderMissingOutputLine_ReturnsMoMustHaveOutputLines` [Unit]
- `ReleaseAsync_AlreadyReleasedOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `StartAsync_ReleasedOrder_TransitionsToInProgress` [Unit]
- `StartAsync_DraftOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `CompleteAsync_InProgressOrder_TransitionsToCompleted_AndPublishesProductionOrderCompletedEvent` [Unit]
- `CompleteAsync_DraftOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `CloseAsync_CompletedOrder_TransitionsToClosed` [Unit]
- `CloseAsync_InProgressOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `CancelAsync_DraftOrderWithoutMovements_TransitionsToCancelled` [Unit]
- `CancelAsync_ReleasedOrderWithoutMovements_TransitionsToCancelled` [Unit]
- `CancelAsync_InProgressOrderWithConsumption_ReturnsInvalidMoStatusTransition` [Unit]
- `CancelAsync_CompletedOrder_ReturnsInvalidMoStatusTransition` [Unit]

### 6.3 Unit Tests — `MaterialConsumptionServiceTests`

- `Record_ValidRequest_PersistsConsumption_AndPublishesMaterialConsumedEvent` [Unit]
- `Record_PublishesMaterialConsumedEvent_WithCorrelationId` [Unit]
- `Record_ReleasedOrder_TransitionsOrderToInProgressOnFirstConsumption` [Unit]
- `Record_DraftOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `Record_CompletedOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `Record_LineIsOutputLine_ReturnsInvalidInputProduct` [Unit]
- `Record_ProductMismatchWithLine_ReturnsInvalidInputProduct` [Unit]
- `Record_InsufficientStock_ReturnsInsufficientInputStock_AndDoesNotPublishEvent` [Unit]
- `Record_BatchTrackedProductWithoutBatch_ReturnsBatchRequired` [Unit]
- `Record_InventoryClientCircuitOpen_ReturnsServiceUnavailable` [Unit]
- `Record_PersistsProductionEventOfTypeMaterialConsumed` [Unit]

### 6.4 Unit Tests — `ProductionOutputServiceTests`

- `Record_ValidRequest_PersistsOutput_AndPublishesProductionOutputEvent` [Unit]
- `Record_PublishesProductionOutputEvent_WithCorrelationId` [Unit]
- `Record_DraftOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `Record_ReleasedOrder_ReturnsInvalidMoStatusTransition` [Unit]
- `Record_LineIsInputLine_ReturnsInvalidOutputProduct` [Unit]
- `Record_RequiresBatch_WhenProductRequiresBatchTracking` [Unit]
- `Record_NonBatchTrackedProductWithoutBatch_Succeeds` [Unit]
- `Record_PersistsProductionEventOfTypeProductionOutputRecorded` [Unit]
- `Record_ZeroQuantity_ReturnsInvalidQuantity` [Unit]

### 6.5 Unit Tests — `WorkCenterServiceTests`

- `Create_ValidRequest_ReturnsCreatedWorkCenter` [Unit]
- `Create_DuplicateCode_ReturnsDuplicateWorkCenterCode` [Unit]
- `Create_InvalidWarehouse_ReturnsInvalidWarehouse` [Unit]
- `Update_NonExistent_ReturnsWorkCenterNotFound` [Unit]
- `Update_AttemptToChangeCode_ReturnsValidationError` [Unit]
- `Deactivate_WorkCenterReferencedByActiveOrder_ReturnsWorkCenterInUse` [Unit]
- `Delete_WorkCenterReferencedByAnyOrder_ReturnsWorkCenterInUse` [Unit]
- `Delete_UnreferencedWorkCenter_DeletesSuccessfully` [Unit]
- `Search_DefaultSort_SortsByNameAscending` [Unit]

### 6.6 Unit Tests — `ProductionEventServiceTests`

- `RecordEventAsync_ValidEvent_PersistsEvent_AndPublishesProductionEventOccurredEvent` [Unit]
- `RecordEventAsync_PublishesEventWithCorrelationId` [Unit]
- `Search_ByEventType_ReturnsMatchingEvents` [Unit]
- `Search_ByEntityTypeAndId_ReturnsMatchingEvents` [Unit]
- `Search_ByDateRange_ReturnsMatchingEvents` [Unit]
- `Search_DefaultSort_SortsByOccurredAtDescending` [Unit]

### 6.7 Unit Tests — `InventoryClient` (extended)

- `GetBomByIdAsync_Returns200WithBomDetail_OnSuccess` [Unit]
- `GetBomByIdAsync_Maps404ToBomNotFound` [Unit]
- `GetBomByIdAsync_CircuitOpen_ReturnsServiceUnavailable` [Unit]

### 6.8 Unit Tests — FluentValidation request validators

- `CreateProductionOrderRequestValidator_MissingParentProduct_Fails` [Unit]
- `CreateProductionOrderRequestValidator_MissingBomId_Fails` [Unit]
- `CreateProductionOrderRequestValidator_ZeroOutputQuantity_Fails` [Unit]
- `CreateProductionOrderRequestValidator_MissingWorkCenterId_Fails` [Unit]
- `CreateProductionOrderRequestValidator_PlannedEndBeforeStart_Fails` [Unit]
- `RecordMaterialConsumptionRequestValidator_ZeroQuantity_Fails` [Unit]
- `RecordMaterialConsumptionRequestValidator_MissingLineId_Fails` [Unit]
- `RecordProductionOutputRequestValidator_ZeroQuantity_Fails` [Unit]
- `RecordProductionOutputRequestValidator_MissingLineId_Fails` [Unit]
- `CreateWorkCenterRequestValidator_MissingCode_Fails` [Unit]
- `CreateWorkCenterRequestValidator_InvalidCodeCharacters_Fails` [Unit]
- `CreateWorkCenterRequestValidator_NegativeCapacity_Fails` [Unit]

### 6.9 Integration Tests — `ProductionOrdersControllerTests`

- `CreateProductionOrder_ValidPayload_Returns201` [Integration]
- `CreateProductionOrder_NonExistentBom_Returns404ProblemDetails` [Integration]
- `CreateProductionOrder_InvalidPayload_Returns400ProblemDetails` [Integration]
- `CreateProductionOrder_Unauthenticated_Returns401` [Integration]
- `CreateProductionOrder_InsufficientPermissions_Returns403` [Integration]
- `GetProductionOrder_ExistingId_Returns200WithLinesAndProgress` [Integration]
- `GetProductionOrder_NonExistentId_Returns404` [Integration]
- `UpdateProductionOrderHeader_DraftOrder_Returns200` [Integration]
- `UpdateProductionOrderHeader_ReleasedOrder_Returns409MoNotEditable` [Integration]
- `ReleaseProductionOrder_DraftOrder_Returns200_AndPublishesProductionEventOccurredEvent` [Integration]
- `StartProductionOrder_ReleasedOrder_Returns200` [Integration]
- `CompleteProductionOrder_InProgressOrder_Returns200_AndPublishesProductionOrderCompletedEvent` [Integration]
- `CancelProductionOrder_DraftOrder_Returns200` [Integration]
- `CancelProductionOrder_InProgressOrderWithConsumption_Returns409` [Integration]
- `SearchProductionOrders_WithFilters_ReturnsMatchingResults` [Integration]
- `SearchProductionOrders_Pagination_ReturnsCorrectPage` [Integration]

### 6.10 Integration Tests — `MaterialConsumptionsControllerTests`

- `RecordConsumption_ValidPayload_Returns201_AndPublishesMaterialConsumedEvent` [Integration]
- `RecordConsumption_DraftOrder_Returns409` [Integration]
- `RecordConsumption_InsufficientStock_Returns409InsufficientInputStock` [Integration]
- `RecordConsumption_BatchTrackedProductWithoutBatch_Returns400BatchRequired` [Integration]
- `RecordConsumption_OutputLine_Returns400InvalidInputProduct` [Integration]

### 6.11 Integration Tests — `ProductionOutputsControllerTests`

- `RecordOutput_ValidPayload_Returns201_AndPublishesProductionOutputEvent` [Integration]
- `RecordOutput_ReleasedOrder_Returns409` [Integration]
- `RecordOutput_BatchTrackedProductWithoutBatch_Returns400BatchRequired` [Integration]
- `RecordOutput_InputLine_Returns400InvalidOutputProduct` [Integration]

### 6.12 Integration Tests — `WorkCentersControllerTests`

- `CreateWorkCenter_ValidPayload_Returns201` [Integration]
- `CreateWorkCenter_DuplicateCode_Returns409` [Integration]
- `CreateWorkCenter_InvalidWarehouse_Returns400` [Integration]
- `GetWorkCenter_ExistingId_Returns200` [Integration]
- `UpdateWorkCenter_ValidPayload_Returns200` [Integration]
- `DeleteWorkCenter_ReferencedByOrder_Returns409WorkCenterInUse` [Integration]
- `DeleteWorkCenter_Unreferenced_Returns204` [Integration]
- `ListWorkCenters_DefaultSort_ReturnsAlphabetical` [Integration]

### 6.13 Integration Tests — `ProductionEventsControllerTests`

- `ListEvents_ByEventType_Returns200` [Integration]
- `ListEvents_ByEntityTypeAndId_Returns200` [Integration]
- `ListEvents_ByDateRange_Returns200` [Integration]
- `ListEvents_Pagination_ReturnsCorrectPage` [Integration]

### 6.14 Integration Tests — Health

- `GetHealthLiveness_Returns200` [Integration]
- `GetHealthReadiness_DbAndRabbitUp_Returns200` [Integration]

---

## 7. Detailed Design

### 7.1 API Endpoints

| Method | Route | Description | Auth | Permission | Success / Error |
|---|---|---|---|---|---|
| **Production Orders** | | | | | |
| POST | `/api/v1/production-orders` | Create MO (auto-populates lines from BOM) | Yes | `production-orders:create` | 201 / 400, 404 `BOM_NOT_FOUND`, 503 `SERVICE_UNAVAILABLE` |
| GET | `/api/v1/production-orders` | List/search MOs (paginated) | Yes | `production-orders:read` | 200 |
| GET | `/api/v1/production-orders/{id:int}` | Get MO by ID (with lines, progress) | Yes | `production-orders:read` | 200 / 404 `MO_NOT_FOUND` |
| PUT | `/api/v1/production-orders/{id:int}` | Update MO header | Yes | `production-orders:update` | 200 / 409 `MO_NOT_EDITABLE` |
| POST | `/api/v1/production-orders/{id:int}/release` | Draft → Released | Yes | `production-orders:update` | 200 / 409 `INVALID_MO_STATUS_TRANSITION` |
| POST | `/api/v1/production-orders/{id:int}/start` | Released → InProgress | Yes | `production-orders:update` | 200 / 409 |
| POST | `/api/v1/production-orders/{id:int}/complete` | InProgress → Completed | Yes | `production-orders:update` | 200 / 409 |
| POST | `/api/v1/production-orders/{id:int}/close` | Completed → Closed | Yes | `production-orders:update` | 200 / 409 |
| POST | `/api/v1/production-orders/{id:int}/cancel` | * → Cancelled (Draft / Released only) | Yes | `production-orders:update` | 200 / 409 |
| **Production Order Lines** | | | | | |
| POST | `/api/v1/production-orders/{moId:int}/lines` | Add Input line (Draft only) | Yes | `production-orders:update` | 201 / 409 |
| PUT | `/api/v1/production-orders/{moId:int}/lines/{lineId:int}` | Update line | Yes | `production-orders:update` | 200 / 409 |
| DELETE | `/api/v1/production-orders/{moId:int}/lines/{lineId:int}` | Remove Input line | Yes | `production-orders:update` | 204 / 409 |
| **Material Consumption** | | | | | |
| POST | `/api/v1/production-orders/{moId:int}/consumption` | Record material consumption | Yes | `production-consumption:create` | 201 / 400, 409 |
| GET | `/api/v1/production-orders/{moId:int}/consumption` | List consumptions for MO | Yes | `production-consumption:read` | 200 |
| **Production Output** | | | | | |
| POST | `/api/v1/production-orders/{moId:int}/output` | Record finished-goods output | Yes | `production-output:create` | 201 / 400, 409 |
| GET | `/api/v1/production-orders/{moId:int}/output` | List outputs for MO | Yes | `production-output:read` | 200 |
| **Work Centers** | | | | | |
| POST | `/api/v1/work-centers` | Create work center | Yes | `work-centers:create` | 201 / 409 |
| GET | `/api/v1/work-centers` | List/search work centers (paginated) | Yes | `work-centers:read` | 200 |
| GET | `/api/v1/work-centers/{id:int}` | Get work center by ID | Yes | `work-centers:read` | 200 / 404 |
| PUT | `/api/v1/work-centers/{id:int}` | Update work center | Yes | `work-centers:update` | 200 / 404 |
| POST | `/api/v1/work-centers/{id:int}/deactivate` | Soft deactivate (IsActive=false) | Yes | `work-centers:update` | 200 / 409 |
| DELETE | `/api/v1/work-centers/{id:int}` | Hard delete (only if unreferenced) | Yes | `work-centers:delete` | 204 / 409 |
| **Production Events** | | | | | |
| GET | `/api/v1/production-events` | List/search production events (paginated) | Yes | `production-events:read` | 200 |
| **Health** | | | | | |
| GET | `/health` | Liveness check | No | — | 200 |
| GET | `/health/ready` | Readiness check (DB + RabbitMQ) | No | — | 200 / 503 |

Every controller MUST be annotated with `[ProducesResponseType(StatusCodes.Status...)]` for each documented outcome (per the always-active rule in `CLAUDE.md` §0.3 / cross-cutting checklist).

### 7.2 Database Schema (new `production` schema)

Cross-schema FKs to `inventory.*` and `auth.*` are **plain INT columns with no EF navigation** per `.claude/context/entities.md`. No actual database-level FK constraint is added across schemas; this matches the SDD-FULF-001 / SDD-PURCH-001 precedent.

**production.WorkCenters**

| Column | Type | Constraints |
|---|---|---|
| Id | INT | PK, IDENTITY(1,1) |
| Code | NVARCHAR(20) | NOT NULL, UNIQUE |
| Name | NVARCHAR(200) | NOT NULL |
| WarehouseId | INT | NOT NULL (cross-schema ref to inventory.Warehouses) |
| Description | NVARCHAR(1000) | NULL |
| CapacityPerHour | DECIMAL(18,4) | NULL |
| Notes | NVARCHAR(2000) | NULL |
| IsActive | BIT | NOT NULL, DEFAULT 1 |
| CreatedAtUtc | DATETIME2(7) | NOT NULL, DEFAULT SYSUTCDATETIME() |
| CreatedByUserId | INT | NOT NULL (cross-schema ref to auth.Users) |
| ModifiedAtUtc | DATETIME2(7) | NULL |
| ModifiedByUserId | INT | NULL (cross-schema ref to auth.Users) |

**production.ProductionOrders**

| Column | Type | Constraints |
|---|---|---|
| Id | INT | PK, IDENTITY(1,1) |
| MoNumber | NVARCHAR(20) | NOT NULL, UNIQUE |
| Status | NVARCHAR(20) | NOT NULL, DEFAULT 'Draft' |
| ParentProductId | INT | NOT NULL (cross-schema ref to inventory.Products) |
| BomId | INT | NOT NULL (cross-schema ref to inventory.BillOfMaterials) |
| PlannedOutputQuantity | DECIMAL(18,4) | NOT NULL |
| WorkCenterId | INT | NOT NULL, FK → production.WorkCenters(Id) |
| DestinationWarehouseId | INT | NOT NULL (cross-schema ref to inventory.Warehouses) |
| PlannedStartDate | DATE | NULL |
| PlannedEndDate | DATE | NULL |
| Notes | NVARCHAR(2000) | NULL |
| CreatedAtUtc | DATETIME2(7) | NOT NULL, DEFAULT SYSUTCDATETIME() |
| CreatedByUserId | INT | NOT NULL |
| ModifiedAtUtc | DATETIME2(7) | NULL |
| ModifiedByUserId | INT | NULL |
| ReleasedAtUtc | DATETIME2(7) | NULL |
| ReleasedByUserId | INT | NULL |
| StartedAtUtc | DATETIME2(7) | NULL |
| StartedByUserId | INT | NULL |
| CompletedAtUtc | DATETIME2(7) | NULL |
| CompletedByUserId | INT | NULL |
| ClosedAtUtc | DATETIME2(7) | NULL |
| ClosedByUserId | INT | NULL |
| CancelledAtUtc | DATETIME2(7) | NULL |
| CancelledByUserId | INT | NULL |

**production.ProductionOrderLines**

| Column | Type | Constraints |
|---|---|---|
| Id | INT | PK, IDENTITY(1,1) |
| ProductionOrderId | INT | NOT NULL, FK → production.ProductionOrders(Id) |
| LineKind | NVARCHAR(10) | NOT NULL — `Input` or `Output` |
| ProductId | INT | NOT NULL (cross-schema ref to inventory.Products) |
| PlannedQuantity | DECIMAL(18,4) | NOT NULL |
| ConsumedQuantity | DECIMAL(18,4) | NOT NULL, DEFAULT 0 — Input lines only. Maintained on write by `MaterialConsumptionService.RecordAsync` (each consumption increments the matching line). |
| ProducedQuantity | DECIMAL(18,4) | NOT NULL, DEFAULT 0 — Output line only. Maintained on write by `ProductionOutputService.RecordAsync` (each output increments the matching line). |
| Notes | NVARCHAR(500) | NULL |

**production.MaterialConsumptions**

| Column | Type | Constraints |
|---|---|---|
| Id | INT | PK, IDENTITY(1,1) |
| ProductionOrderId | INT | NOT NULL, FK → production.ProductionOrders(Id) |
| ProductionOrderLineId | INT | NOT NULL, FK → production.ProductionOrderLines(Id) |
| ProductId | INT | NOT NULL (cross-schema ref to inventory.Products) |
| WarehouseId | INT | NOT NULL (cross-schema ref to inventory.Warehouses) |
| LocationId | INT | NULL (cross-schema ref to inventory.StorageLocations) |
| BatchId | INT | NULL (cross-schema ref to inventory.Batches) |
| Quantity | DECIMAL(18,4) | NOT NULL |
| Notes | NVARCHAR(500) | NULL |
| ConsumedAtUtc | DATETIME2(7) | NOT NULL, DEFAULT SYSUTCDATETIME() |
| ConsumedByUserId | INT | NOT NULL |

**production.ProductionOutputs**

| Column | Type | Constraints |
|---|---|---|
| Id | INT | PK, IDENTITY(1,1) |
| ProductionOrderId | INT | NOT NULL, FK → production.ProductionOrders(Id) |
| ProductionOrderLineId | INT | NOT NULL, FK → production.ProductionOrderLines(Id) |
| ProductId | INT | NOT NULL (cross-schema ref to inventory.Products) |
| WarehouseId | INT | NOT NULL (cross-schema ref to inventory.Warehouses) |
| LocationId | INT | NULL (cross-schema ref to inventory.StorageLocations) |
| BatchId | INT | NULL (cross-schema ref to inventory.Batches) |
| Quantity | DECIMAL(18,4) | NOT NULL |
| Notes | NVARCHAR(500) | NULL |
| ProducedAtUtc | DATETIME2(7) | NOT NULL, DEFAULT SYSUTCDATETIME() |
| ProducedByUserId | INT | NOT NULL |

**production.ProductionEvents**

| Column | Type | Constraints |
|---|---|---|
| Id | INT | PK, IDENTITY(1,1) |
| EventType | NVARCHAR(50) | NOT NULL |
| EntityType | NVARCHAR(50) | NOT NULL |
| EntityId | INT | NOT NULL |
| UserId | INT | NOT NULL |
| OccurredAtUtc | DATETIME2(7) | NOT NULL, DEFAULT SYSUTCDATETIME() |
| MoNumber | NVARCHAR(20) | NULL — denormalized |
| WorkCenterName | NVARCHAR(200) | NULL — denormalized |
| CorrelationId | NVARCHAR(36) | NULL |
| Payload | NVARCHAR(MAX) | NULL |

### Indexes

| Name | Table | Columns | Type |
|---|---|---|---|
| IX_ProductionOrders_MoNumber | ProductionOrders | MoNumber | Unique |
| IX_ProductionOrders_Status | ProductionOrders | Status | Non-unique |
| IX_ProductionOrders_ParentProductId | ProductionOrders | ParentProductId | Non-unique |
| IX_ProductionOrders_WorkCenterId | ProductionOrders | WorkCenterId | Non-unique |
| IX_ProductionOrders_DestinationWarehouseId | ProductionOrders | DestinationWarehouseId | Non-unique |
| IX_ProductionOrders_CreatedAtUtc | ProductionOrders | CreatedAtUtc | Non-unique |
| IX_ProductionOrderLines_ProductionOrderId | ProductionOrderLines | ProductionOrderId | Non-unique |
| IX_ProductionOrderLines_MoId_Kind_ProductId | ProductionOrderLines | ProductionOrderId, LineKind, ProductId | Unique |
| IX_WorkCenters_Code | WorkCenters | Code | Unique |
| IX_WorkCenters_WarehouseId | WorkCenters | WarehouseId | Non-unique |
| IX_WorkCenters_Name | WorkCenters | Name | Non-unique |
| IX_MaterialConsumptions_ProductionOrderId | MaterialConsumptions | ProductionOrderId | Non-unique |
| IX_MaterialConsumptions_ProductId | MaterialConsumptions | ProductId | Non-unique |
| IX_MaterialConsumptions_ConsumedAtUtc | MaterialConsumptions | ConsumedAtUtc | Non-unique |
| IX_ProductionOutputs_ProductionOrderId | ProductionOutputs | ProductionOrderId | Non-unique |
| IX_ProductionOutputs_ProductId | ProductionOutputs | ProductId | Non-unique |
| IX_ProductionOutputs_ProducedAtUtc | ProductionOutputs | ProducedAtUtc | Non-unique |
| IX_ProductionEvents_EventType | ProductionEvents | EventType | Non-unique |
| IX_ProductionEvents_EntityType_EntityId | ProductionEvents | EntityType, EntityId | Non-unique |
| IX_ProductionEvents_OccurredAtUtc | ProductionEvents | OccurredAtUtc | Non-unique |
| IX_ProductionEvents_CorrelationId | ProductionEvents | CorrelationId | Filtered (WHERE CorrelationId IS NOT NULL) |

The migration script that creates this schema MUST follow the project's database conventions per `.claude/context/database` / `~/.claude/rules/database.md`: `IF NOT EXISTS` guards on every `CREATE`, `DATETIME2(7)` with `SYSUTCDATETIME()`, named constraints (`PK_*`, `FK_*`, `IX_*`), Fluent API only (no Data Annotations).

### 7.3 MassTransit Event Contracts

All event records live in `src/Warehouse.ServiceModel/Events/` and are `sealed record` types implementing the project-wide `ICorrelatedEvent` interface (per `PurchaseEventOccurredEvent.cs`). Required event files:

- `src/Warehouse.ServiceModel/Events/MaterialConsumedEvent.cs`
- `src/Warehouse.ServiceModel/Events/ProductionOutputEvent.cs`
- `src/Warehouse.ServiceModel/Events/ProductionOrderCompletedEvent.cs`
- `src/Warehouse.ServiceModel/Events/ProductionEventOccurredEvent.cs`

Each event MUST include `CorrelationId` (string?) and MUST be populated from `ICorrelationIdAccessor` before publish. Publishing is fire-and-forget wrapped in try/catch with NLog structured logging on failure (per `CLAUDE.md` §4 item 4 and `SDD-INFRA-001` §2.5).

### 7.4 Cross-Service Clients — `IInventoryClient` extension

This spec EXTENDS the existing `IInventoryClient` interface (per `CHG-ENH-007` §7) with one new method. Rationale for extending the existing client rather than introducing a new `IBomClient`: the Inventory service is already the owner of `inventory.BillOfMaterials` (per `SDD-INV-001` §2.4), and Production has no other domain reason to talk to Inventory through a separate boundary. A single typed client keeps Polly policy configuration, base address, and bearer-token forwarding centralized.

Add to `src/Warehouse.ServiceModel/Clients/IInventoryClient.cs`:

```csharp
/// <summary>
/// Fetches a Bill of Materials by its primary key.
/// </summary>
Task<Result<BomDetailDto>> GetBomByIdAsync(int id, CancellationToken cancellationToken);
```

The corresponding HTTP adapter MUST live in `src/Warehouse.Infrastructure/Clients/InventoryClient.cs` and call `GET /api/v1/products/{productId}/bom` (or a new `GET /api/v1/bom/{id}` endpoint — implementator's call, depending on which Inventory route serves a BOM by its ID). Mapping rules:

- `200 OK` → `Result.Success(bomDetailDto)`.
- `404 Not Found` → `Result.Failure(InventoryErrorCodes.BomNotFound /* = "BOM_NOT_FOUND" */)`.
- Polly circuit open / network failure → `Result.Failure(CommonErrorCodes.ServiceUnavailable)` (existing constant per `CHG-ENH-007`).

`BomDetailDto` (in `Warehouse.ServiceModel/DTOs/Inventory/`) MUST expose: `Id`, `ParentProductId`, `ParentProductName`, `Name`, `Version`, `EffectiveDate`, and a collection of `BomLines` (`ChildProductId`, `ChildProductName`, `Quantity`).

### 7.5 Sequence Generator — new `MO` key

This spec REQUIRES adding a new entry to `SDD-INFRA-003` §2.1 sequence definitions table (reflective update — Production.API does NOT define its own sequence definitions):

| Sequence Key | Format Pattern | Example Output | Reset Policy | Padding | Used By |
|---|---|---|---|---|---|
| `MO` | `MO-{yyyyMMdd}-{nnnn}` | `MO-20260522-0001` | Daily | 4 | Production — Manufacturing Orders |

The key `MO` is chosen to avoid collision with the existing `PO` (purchase orders) sequence and is short enough to remain readable. The implementator MUST add this to `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` and MUST register it for the `ProductionDbContext`.

### 7.6 DI Registration (Composition Root)

`src/Interfaces/Production/Warehouse.Production.API/Program.cs` MUST register, following the Purchasing.API precedent:

- `AddControllers()` + `AddProblemDetails()` + custom FluentValidation factory (per `CHG-ENH-005`)
- `AddDbContext<ProductionDbContext>(...)` with the connection string from `ConnectionStrings:WarehouseDatabase`
- `AddWarehouseAuth(configuration)` — JWT + permission policy (per `SDD-AUTH-001` / `SDD-INFRA-001`)
- `AddCorrelationId()` + `UseMiddleware<CorrelationIdMiddleware>()` (first in the pipeline)
- `AddSequenceGenerator()` — registers `ISequenceGenerator` scoped (per `SDD-INFRA-003` §2.6)
- `AddWarehouseMessageBus(configuration)` — MassTransit + RabbitMQ
- `AddWarehouseHttpClient<IInventoryClient, InventoryClient>(baseAddress)` with `forwardBearerToken: true` (per `CHG-ENH-007`)
- `AddWarehouseHealthChecks(configuration)` — liveness + readiness (DB + RabbitMQ)
- AutoMapper profile `ProductionMappingProfile` in `src/Warehouse.Mapping/Profiles/Production/ProductionMappingProfile.cs`
- Domain services: `IProductionOrderService`, `IMaterialConsumptionService`, `IProductionOutputService`, `IWorkCenterService`, `IProductionEventService` (all scoped, with their concrete implementations in `src/Interfaces/Production/Warehouse.Production.API/Services/`)
- NLog via `UseNLog()` with structured templates (per `CLAUDE.md` §0.1)

### 7.7 Configuration (`appsettings.json.template`)

`src/Interfaces/Production/Warehouse.Production.API/appsettings.json.template` MUST include:

```jsonc
{
  "ConnectionStrings": { "WarehouseDatabase": "<PLACEHOLDER>" },
  "Jwt": {
    "Issuer": "<PLACEHOLDER>",
    "Audience": "<PLACEHOLDER>",
    "SigningKey": "<PLACEHOLDER>",
    "AccessTokenLifetimeMinutes": 15
  },
  "Services": {
    "Inventory": { "BaseAddress": "<PLACEHOLDER>" }
  },
  "RabbitMq": {
    "Host": "<PLACEHOLDER>",
    "Username": "<PLACEHOLDER>",
    "Password": "<PLACEHOLDER>"
  },
  "Redis": { "ConnectionString": "<PLACEHOLDER>" },
  "Loki": { "Url": "<PLACEHOLDER>" },
  "Jaeger": { "Endpoint": "<PLACEHOLDER>" },
  "Kestrel": { "Endpoints": { "Http": { "Url": "http://+:5008" } } }
}
```

The real `appsettings.json` is gitignored (`CLAUDE.md` §0.1 Configuration File Policy).

---

## 8. Permissions (RBAC)

The implementator MUST seed the following permissions into `auth.Permissions` (per `SDD-AUTH-001`):

| Permission | Description |
|---|---|
| `production-orders:create` | Create production orders |
| `production-orders:read` | View production orders |
| `production-orders:update` | Update / transition production orders |
| `production-consumption:create` | Record material consumption |
| `production-consumption:read` | View material consumptions |
| `production-output:create` | Record finished-goods output |
| `production-output:read` | View finished-goods outputs |
| `work-centers:create` | Create work centers |
| `work-centers:read` | View work centers |
| `work-centers:update` | Update / deactivate work centers |
| `work-centers:delete` | Hard-delete unreferenced work centers |
| `production-events:read` | Query production event history |

---

## 9. Affected System Specs

| Spec ID | Impact | Type |
|---|---|---|
| `SDD-INV-002` | New consumers of `StockMovementReason.ProductionConsumption` and `ProductionOutput` (already defined). No spec change required — this is a usage-only impact. | Reflective (no edit) |
| `SDD-INV-001` | `BillOfMaterials` is now consumed cross-service via `IInventoryClient.GetBomByIdAsync`. SHOULD add a one-line reflective note in §2.4 mentioning the cross-service caller. | Reflective edit (small) |
| `SDD-INFRA-001` | `IInventoryClient` gains `GetBomByIdAsync(int id, CancellationToken)` and the new `BomDetailDto`. Add to §2.12 (typed-clients section). | Reflective edit (small) |
| `SDD-INFRA-003` | Adds new sequence key `MO` (format `MO-{yyyyMMdd}-{nnnn}`, daily reset, 4-digit padding) to the §2.1 table. | Reflective edit (one row) |
| `SDD-EVTLOG-001` | Adds new MassTransit consumer for `ProductionEventOccurredEvent`. Add new §2.2.x sub-section. | Reflective edit |
| `CHG-ENH-007` | The cross-service-validation pattern is extended by one method. Out-of-PR note only (the change is finalized; further extensions live under new specs). | Documentation note |
| `MICROSERVICES-PLAN.md` | Phase 3 progress: mark Production planned → in progress when implementation starts. | Status update |

---

## 10. Frontend Scope (Appendix — to be split into SDD-UI-006)

Phase 6 of the pipeline (`implement-frontend`) will produce `SDD-UI-006-production-spa` as a separate spec, following the precedent of `SDD-UI-004-purchasing-spa` and `SDD-UI-005-fulfillment-spa`. This spec deliberately does NOT define the SPA but notes the surface:

- Module path: `frontend/src/features/production/`
- Listing views: production orders, work centers, material consumptions, production outputs, production events
- Form organisms (all dual-mode `dialog`/`page` per `SDD-UI-002`): `ProductionOrderFormDialog`, `WorkCenterFormDialog`, `MaterialConsumptionFormDialog`, `ProductionOutputFormDialog`
- Detail pages: `ProductionOrderDetailPage` (with status-machine action chips, line tables, consumption + output tabs, event history tab)
- Back navigation via `useGoBack` (per `CLAUDE.md` §0.3 row B)
- Density wired through `vm.layout.vuetifyDensity`
- API error mapping via `getApiErrorMessage(err, t)`
- `X-Correlation-ID` propagation via the shared Axios client

### Frontend i18n keys to add (both `en.ts` and `bg.ts`)

The implementator MUST add the following keys to BOTH `frontend/src/shared/i18n/locales/en.ts` and `frontend/src/shared/i18n/locales/bg.ts` in the SAME PR as the backend (per `CLAUDE.md` §0.3 row B "i18n placeholder/text sync"). Only the error-code namespace is required from this spec; the full SPA tree will be added by `SDD-UI-006`:

- `errors.MO_NOT_FOUND`
- `errors.MO_NOT_EDITABLE`
- `errors.INVALID_MO_STATUS_TRANSITION`
- `errors.MO_MUST_HAVE_INPUT_LINES`
- `errors.MO_MUST_HAVE_OUTPUT_LINES`
- `errors.WORK_CENTER_NOT_FOUND`
- `errors.DUPLICATE_WORK_CENTER_CODE`
- `errors.WORK_CENTER_IN_USE`
- `errors.INVALID_BOM`
- `errors.BOM_NOT_FOUND`
- `errors.INVALID_INPUT_PRODUCT`
- `errors.INVALID_OUTPUT_PRODUCT`
- `errors.INSUFFICIENT_INPUT_STOCK`
- `errors.BATCH_REQUIRED` (only if not already present from `SDD-INV-002` — the implementator MUST check before adding)
- `errors.INVALID_LINE_KIND`
- `errors.DUPLICATE_MO_LINE`
- `errors.INVALID_WORK_CENTER_CODE`
- `errors.INVALID_WORK_CENTER_NAME`
- `errors.INVALID_CAPACITY`
- `errors.INVALID_DATE`

---

## 11. Acceptance Criteria

- [ ] Production orders can be created, updated, released, started, completed, closed, and cancelled following the documented status machine.
- [ ] Production-order lines are auto-populated from a referenced Inventory BOM at creation time.
- [ ] Order header/lines are only mutable while `Draft`.
- [ ] Material consumption records are persisted and publish `MaterialConsumedEvent` with the ambient correlation ID.
- [ ] Finished-goods output records are persisted and publish `ProductionOutputEvent` with the ambient correlation ID.
- [ ] Inventory creates `StockMovement` rows with reasons `ProductionConsumption` and `ProductionOutput` upon consuming the events (this is verified at the Inventory side; Production tests verify only event publishing).
- [ ] Batch tracking is enforced when the input/output product's `RequiresBatchTracking = true`.
- [ ] Work centers support full CRUD with soft deactivation and hard-delete blocked when referenced.
- [ ] Every state-changing operation writes a row to `production.ProductionEvents` and publishes `ProductionEventOccurredEvent` for EventLog.
- [ ] All endpoints require JWT + permission per the permissions matrix in §8.
- [ ] All errors return RFC 7807 ProblemDetails with `title` = machine code and `errors` dictionary for validation failures.
- [ ] Correlation IDs flow from inbound HTTP → MassTransit events → database event rows.
- [ ] Health checks expose liveness and DB + RabbitMQ readiness.
- [ ] The `MO` sequence key is registered in `Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` and `SDD-INFRA-003` reflects it.
- [ ] `IInventoryClient.GetBomByIdAsync` is added to `Warehouse.ServiceModel/Clients/IInventoryClient.cs` and implemented in `Warehouse.Infrastructure/Clients/InventoryClient.cs`.
- [ ] `ProductionErrorCodes.cs` exists in `Warehouse.Common/ErrorCodes/` with every constant referenced by §4.
- [ ] i18n keys in §10 are added to BOTH `en.ts` and `bg.ts`.

---

## Key Files (planned)

- `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionOrdersController.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionOrderLinesController.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Controllers/MaterialConsumptionsController.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionOutputsController.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Controllers/WorkCentersController.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Controllers/ProductionEventsController.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/Interfaces/IProductionOrderService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/ProductionOrderService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/Interfaces/IMaterialConsumptionService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/MaterialConsumptionService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/Interfaces/IProductionOutputService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/ProductionOutputService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/Interfaces/IWorkCenterService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/WorkCenterService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/Interfaces/IProductionEventService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Services/ProductionEventService.cs`
- `src/Interfaces/Production/Warehouse.Production.API/Program.cs`
- `src/Interfaces/Production/Warehouse.Production.API/appsettings.json.template`
- `src/Databases/Warehouse.Production.DBModel/ProductionDbContext.cs`
- `src/Databases/Warehouse.Production.DBModel/Models/ProductionOrder.cs`
- `src/Databases/Warehouse.Production.DBModel/Models/ProductionOrderLine.cs`
- `src/Databases/Warehouse.Production.DBModel/Models/WorkCenter.cs`
- `src/Databases/Warehouse.Production.DBModel/Models/MaterialConsumption.cs`
- `src/Databases/Warehouse.Production.DBModel/Models/ProductionOutput.cs`
- `src/Databases/Warehouse.Production.DBModel/Models/ProductionEvent.cs`
- `src/Databases/Warehouse.Production.DBModel/Configurations/*.cs` (one Fluent API config per entity)
- `src/Warehouse.ServiceModel/Requests/Production/CreateProductionOrderRequest.cs` (+ validator)
- `src/Warehouse.ServiceModel/Requests/Production/UpdateProductionOrderHeaderRequest.cs` (+ validator)
- `src/Warehouse.ServiceModel/Requests/Production/RecordMaterialConsumptionRequest.cs` (+ validator)
- `src/Warehouse.ServiceModel/Requests/Production/RecordProductionOutputRequest.cs` (+ validator)
- `src/Warehouse.ServiceModel/Requests/Production/CreateWorkCenterRequest.cs` (+ validator)
- `src/Warehouse.ServiceModel/DTOs/Production/*.cs`
- `src/Warehouse.ServiceModel/Events/MaterialConsumedEvent.cs`
- `src/Warehouse.ServiceModel/Events/ProductionOutputEvent.cs`
- `src/Warehouse.ServiceModel/Events/ProductionOrderCompletedEvent.cs`
- `src/Warehouse.ServiceModel/Events/ProductionEventOccurredEvent.cs`
- `src/Warehouse.ServiceModel/Clients/IInventoryClient.cs` (extended with `GetBomByIdAsync`)
- `src/Warehouse.ServiceModel/DTOs/Inventory/BomDetailDto.cs` (new — shared cross-service DTO)
- `src/Warehouse.Infrastructure/Clients/InventoryClient.cs` (extended implementation)
- `src/Warehouse.Infrastructure/Sequences/SequenceDefinitions.cs` (new `MO` entry)
- `src/Warehouse.Common/ErrorCodes/ProductionErrorCodes.cs` (new)
- `src/Warehouse.Mapping/Profiles/Production/ProductionMappingProfile.cs`
- `src/Interfaces/Production/Warehouse.Production.API.Tests/` (unit + integration test projects)
- `frontend/src/shared/i18n/locales/en.ts` (new `errors.*` keys per §10)
- `frontend/src/shared/i18n/locales/bg.ts` (new `errors.*` keys per §10)

---

## Open Questions (must be answered before Phase 2 implementation)

1. **BOM output quantity per batch.** `inventory.BillOfMaterials` (per `SDD-INV-001` §2.4) does not currently expose an "output quantity per batch" — the BOM lines specify component quantities per single unit of the parent product. The spec assumes a default multiplier of `PlannedOutputQuantity` (1 batch = `PlannedOutputQuantity` units of parent). If the BOM schema later adds a `BatchSize` / `OutputQuantityPerBatch` column, the multiplier MUST be revised. The implementator SHOULD confirm with the Inventory owner whether such a column is anticipated before Phase 2.

2. **Inventory route for `GET BomById`.** `SDD-INV-001` §5 currently lists only `GET /api/v1/products/{productId}/bom` (BOM by parent product), not by BOM ID. The implementator MUST either:
   - (a) extend the Inventory API with a new `GET /api/v1/bom/{id:int}` endpoint, OR
   - (b) shape `IInventoryClient.GetBomByIdAsync` to call `GET /api/v1/products/{productId}/bom` using the parent product ID (which would require the Production caller to know the parent product ID anyway — feasible, since the request already carries it).
   Recommend option (b) for v1 (no Inventory contract churn). Final call belongs to the implementator + Inventory owner.

3. **Reversal of stock movements on cancel.** The spec forbids cancelling an order with movements (per §2.1.6 / V41). An alternative behaviour — cancel + auto-issue compensating adjustments — is out of scope for v1 and SHOULD be revisited in a future CHG once the operational impact is known.

4. **Over-production tolerance.** v1 permits unlimited over-production (cumulative output > planned). Whether to add a configurable tolerance or hard cap is a future-quality concern.

5. **`ConsumedQuantity` / `ProducedQuantity` on `ProductionOrderLines`.** ~~The schema can either maintain these denormalized columns or compute them on read.~~ **Resolved (2026-05-23):** maintenance-on-write — each `MaterialConsumptionService.RecordAsync` / `ProductionOutputService.RecordAsync` call increments the matching line column (see §7.2). This mirrors `PurchaseOrderLines.ReceivedQuantity` (SDD-PURCH-001 §6).
