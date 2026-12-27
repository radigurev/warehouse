# SDD-QUAL-001 — Quality Operations

> Status: Implemented
> Last updated: 2026-12-27
> Owner: TBD
> Category: Core
> Source of truth: Authoritative (this spec defines target behavior; the implementator MUST match it)

## 1. Context & Scope

This spec defines the Quality Operations domain for the Warehouse system. It covers the lifecycle of **quality tests** (master data), **inspection orders** (test requests triggered by goods receipts, production output, or manual creation), **test executions** (immutable results), **quality holds** (block tuples of `(ProductId, BatchId, WarehouseId, LocationId)` from picking/shipping), and an immutable **quality events** audit log. The Quality service is the **fourth microservice to participate in inter-service messaging** via MassTransit/RabbitMQ. It is a **consumer of upstream lifecycle events** (`GoodsReceiptCompletedEvent` from Purchasing per `SDD-PURCH-001`, and `ProductionOutputEvent` from Production per `SDD-PROD-001` §2.7.2) and a **publisher of quality-decision events** (`QualityHoldPlacedEvent`, `QualityHoldReleasedEvent`, `QualityInspectionCompletedEvent`, `QualityInspectionFailedEvent`) that downstream services (Inventory, Fulfillment) will consume in future change specs.

**ISA-95 Conformance:** Conforms to ISA-95 Part 3 §6.6 (Quality Test Execution Management — Quality Test Definition, Quality Test Request, Quality Test Result), Part 2 §7 (Material Model — material status / material lot tracking for hold semantics), and Part 3 §6.4 (Operations Performance — failed-test reporting). The `QualityTest` entity maps to ISA-95 **Quality Test Definition**, `InspectionOrder` maps to **Quality Test Request**, `TestExecution` maps to **Quality Test Result**, `QualityHold` participates in **Material Status Management** (Part 2 §7), and `QualityEvent` maps to **Operations Event**. Every state-changing operation produces an immutable operations-event row per ISA-95 Rule 10, and immutable test executions enforce traceability per ISA-95 Part 3 Quality Information Model.

**Service:** `Warehouse.Quality.API`
**Schema:** `quality`
**Port:** 5009
**DbContext:** `QualityDbContext`
**Phase:** Microservices plan Phase 3 (`docs/MICROSERVICES-PLAN.md` §"Phase 3 — Quality.API")

### In scope (v1)

- **Quality Test Definitions** — `QualityTest` master records (code, name, measurement specs, acceptance criteria, version, status). CRUD plus soft retire via status transition.
- **Inspection Orders** — `InspectionOrder` with status machine `Draft → InProgress → Completed → Closed → Cancelled`. Carries one or more `InspectionLine` rows; each line associates a `QualityTest` with a sampled batch (`(ProductId, BatchId)` tuple, optionally narrowed to `WarehouseId` / `LocationId`).
- **Test Execution** — `TestExecution`: records the result of one inspection line (numeric value, boolean value, or pass/fail). Auto-evaluated against the acceptance criteria carried on the linked `QualityTest`. **Immutable** — re-tests create new `TestExecution` rows; existing rows are never updated.
- **Quality Holds** — `QualityHold` entity placing a hold on a `(ProductId, BatchId, WarehouseId?, LocationId?)` tuple to block picking / shipping. Hold publish/release are emitted as `QualityHoldPlacedEvent` / `QualityHoldReleasedEvent`. **Consumer-side blocking** (Inventory / Fulfillment reacting to the events to actually reject picks or deduct from `available`) is OUT of scope for v1 — see "Out of scope" below.
- **Quality Events** — `QualityEvent` immutable audit log persisted to `quality.QualityEvents` and republished as `QualityEventOccurredEvent` for the EventLog service (mirrors `ProductionEventOccurredEvent` and `PurchaseEventOccurredEvent` per `SDD-EVTLOG-001`).
- **Goods-receipt inspection trigger** — `GoodsReceiptCompletedEventConsumer` MUST create a "receiving" `InspectionOrder` automatically when any line on the completed receipt references a `Product` with `RequiresInspection = true` (see Open Question OQ-2 — v1 ships the consumer; product-side `RequiresInspection` is a Phase 2 reflective update to `SDD-INV-001`).
- **Production output inspection trigger** — `ProductionOutputInspectionConsumer` MUST create an "in-process / final" `InspectionOrder` automatically when the produced product carries `RequiresInspection = true`.
- **Document number generation** via `ISequenceGenerator` with two new sequence keys: `QI` (Quality Inspection) and `QT` (Quality Test code, only when auto-generated — see V1). Added reflectively to `SDD-INFRA-003` in Phase 2.
- **Cross-cutting compliance** — correlation-ID propagation on every published event (CHG-ENH-006), ProblemDetails error responses with codes from a new `QualityErrorCodes.cs` constants file (CHG-ENH-005), JWT/RBAC authorization with permission constants `quality-tests:{read,create,update,delete}`, `quality-inspections:{read,create,update}`, `quality-holds:{read,create,release}`, `quality-events:read`, NLog structured logging, liveness/readiness health checks, Polly resilience on outbound HttpClients.
- **Optional typed-HttpClient outbound** — `IInventoryClient` extension for `GetBatchByIdAsync` to validate batch references at inspection-order creation time (Phase 2 may opt for "validate the tuple only at hold time" instead — flagged as Open Question OQ-1).

### Out of scope (deferred to future CHG specs)

- **Quality-hold consumer side.** v1 emits `QualityHoldPlacedEvent` / `QualityHoldReleasedEvent`; the Inventory and Fulfillment consumers that act on those events (block picks, deduct from `available` stock, refuse shipment) are separate CHGs that follow the same pattern as `CHG-FEAT-008` (the Inventory-side production-event consumers). The Quality service is "fire-and-forget" for these holds in v1 — downstream services do not yet react.
- **RMA (Return Merchandise Authorization)** workflow. RMA is a Customer / Fulfillment-driven flow that calls into Quality for the inspection decision; it deserves its own SDD (`SDD-RMA-001`). Defer.
- **Rework workflow** — re-issuing materials against a failed inspection, recording rework hours, looping a production order back to `InProgress`. Defer to a future CHG that lands after Production gains rework support.
- **Certificates of Analysis / Compliance (CoA / CoC)** PDF generation. Defer.
- **Non-Conformance Report (NCR) entity and workflow.** v1 emits `QualityInspectionFailedEvent` so downstream consumers (or a human) can act, but does NOT introduce an NCR entity, NCR status machine, root-cause taxonomy, or corrective-action tracking.
- **Statistical sampling plans (AQL, MIL-STD-105E, etc.).** v1 inspects either 100% (one inspection line per receipt/output line) or a fixed-quantity sample explicitly specified by the user; statistical sampling is a separate CHG.
- **Inspection scheduling / calendar.** v1 creates inspection orders eagerly from events or on manual creation; there is no calendar / scheduler / due-date enforcement.
- **Skip-lot / reduced-inspection policies** based on supplier or product history. Defer.
- **Calibration management** for measurement instruments. Defer to a future CHG.
- **Frontend SPA module.** A dedicated UI spec (`SDD-UI-007-quality-spa`, not yet authored) will follow the SPA precedent set by `SDD-UI-004` / `SDD-UI-005`. §10 of this spec sketches the v1 frontend scope.
- **Outbox pattern for guaranteed event delivery.** Quality follows the existing fire-and-forget try/catch publishing pattern (`CLAUDE.md` §4 "Known Deviations" item 4).

### Related specs (cross-references)

- `SDD-AUTH-001` — JWT authentication and `[RequirePermission("resource:action")]` authorization apply to every Quality endpoint.
- `SDD-INV-001` — `Product` provides the `RequiresInspection` flag (Phase 2 reflective add) and the source of product metadata; `BillOfMaterials` is NOT referenced from Quality v1.
- `SDD-INV-002` — `Batch` is the canonical lot record; `QualityHold` tuples include `BatchId`; the consumer-side hold enforcement (deferred) will read here.
- `SDD-INV-003` — `Warehouse` and `StorageLocation` are referenced by `QualityHold` tuples (cross-schema, plain integer FKs without enforced cross-DB FK constraint).
- `SDD-PURCH-001` — Quality consumes `GoodsReceiptCompletedEvent` published by Purchasing.
- `SDD-PROD-001` — Quality consumes `ProductionOutputEvent` published by Production; the immutable event-log pattern and `*EventOccurredEvent` are mirrored here.
- `SDD-FULF-001` — Future consumer of `QualityHoldPlacedEvent` (out of scope for v1, called out as a forward dependency).
- `SDD-INFRA-001` — Correlation-ID propagation, `BaseApiController`, MassTransit registration, typed-HttpClient pattern.
- `SDD-INFRA-003` — Sequence generation; this spec introduces sequence keys `QI` and (optionally) `QT`.
- `SDD-EVTLOG-001` — Centralized event logging; this spec adds `QualityEventOccurredEvent` to the existing TPT event table set.
- `CHG-ENH-005` — Error-code constants in `Warehouse.Common/ErrorCodes/*.cs`; this spec adds `QualityErrorCodes.cs`.
- `CHG-ENH-006` — Correlation-ID flow on every published event; every event contract introduced here MUST include `CorrelationId`.
- `CHG-ENH-007` — Cross-service validation via typed HttpClients; this spec may extend `IInventoryClient` (see §7.4 and OQ-1).
- `CHG-ENH-008` — Consumer-side correlation propagation; the Quality consumers MUST honor the inbound `CorrelationId` filter.
- `CHG-FEAT-008` — Inventory-side consumer pattern (idempotency via `SourceEventId`). The Quality `InspectionOrder` table follows the same idempotency pattern: a unique `SourceEventId` per upstream event prevents duplicate inspection-order creation on retries.

---

## 2. Behavior

### 2.1 Quality Test Definitions

#### 2.1.1 Create Quality Test

- The system MUST support creating a `QualityTest` with: code (optional — auto-generated when omitted via `ISequenceGenerator` key `QT`), name, optional description, **measurement kind** (one of `Numeric`, `Boolean`, `Visual`), **acceptance-criteria payload** (kind-specific — see §2.1.2), unit of measure (optional, only relevant when `MeasurementKind = Numeric`), and version (defaults to `1`).
- The system MUST set the initial status to `Draft`.
- The system MUST enforce that the test code is unique across **all active and retired** quality tests (the same code MUST NOT be re-used for a different test even after retirement; new versions of the same test increment `Version` and share the code via the `(Code, Version)` natural key — see V1).
- The system MUST record `CreatedAtUtc` and `CreatedByUserId` on creation.
- The system MUST persist a `QualityEvent` row with `EventType = QualityTestCreated` and publish `QualityEventOccurredEvent` per §2.6.

#### 2.1.2 Acceptance Criteria (per measurement kind)

The acceptance criteria are stored as a single discriminated JSON column on `QualityTest.AcceptanceCriteria` (see Open Question OQ-3 — v1 ships JSON; a future CHG may move to a discriminated set of child entities). The validator MUST enforce the shape per measurement kind:

- **`Numeric`** — required: at least one of `Min` (decimal, inclusive lower bound) or `Max` (decimal, inclusive upper bound). If both are provided, `Min ≤ Max`. Optional: `Target` (decimal, must satisfy `Min ≤ Target ≤ Max` when bounds are present). MUST reject if neither bound is provided. Optional: `DecimalPlaces` (int, 0–6, controls display rounding).
- **`Boolean`** — required: `ExpectedValue` (`true` or `false`). Optional: `ExpectedLabel` (string, e.g., "Passed").
- **`Visual`** — required: nothing (the result is pass/fail with an optional free-text note). The criteria payload MUST be the empty object `{}`.

#### 2.1.3 Update Quality Test

- The system MUST permit updating: name, description, acceptance criteria (only while status is `Draft`), unit of measure (only while status is `Draft`).
- The system MUST NOT permit changing `Code`, `MeasurementKind`, or `Version` after creation. Attempting to do so MUST return HTTP 400 with code `QT_FIELD_NOT_EDITABLE`.
- Updating acceptance criteria or unit of measure on an `Active` test MUST return HTTP 409 with code `QT_NOT_EDITABLE` (use the "new version" path instead — §2.1.4).
- The system MUST update `ModifiedAtUtc` and `ModifiedByUserId` on every update.

#### 2.1.4 Quality Test Status Machine

| From | To | Trigger | Rules |
|---|---|---|---|
| `Draft` | `Active` | `POST /api/v1/quality-tests/{id}/activate` | Test must have valid acceptance criteria per its kind. |
| `Active` | `Retired` | `POST /api/v1/quality-tests/{id}/retire` | Allowed at any time; existing inspection lines referencing the test continue to execute. |
| `Draft` | `Retired` | `POST /api/v1/quality-tests/{id}/retire` | Allowed to abandon a never-activated test. |

- Any other transition MUST return HTTP 409 with code `INVALID_QT_STATUS_TRANSITION`.
- A retired `QualityTest` MUST NOT be referenced by any **newly created** `InspectionLine`. Attempting to create a new inspection line that references a `Retired` test MUST return HTTP 409 with code `QT_RETIRED`.
- Already-existing `InspectionLine` rows that reference a now-retired `QualityTest` MUST continue to be executable (i.e., a `TestExecution` can still be recorded for them).
- The system MUST record `RetiredAtUtc` / `RetiredByUserId` and `ActivatedAtUtc` / `ActivatedByUserId` on the corresponding transitions.

#### 2.1.5 Create New Version of a Quality Test

- The system MUST support `POST /api/v1/quality-tests/{id}/new-version` which creates a **new `QualityTest` row** with the same `Code`, `Version = previous.Version + 1`, copies of name / description / measurement kind, **empty acceptance criteria payload** (must be re-supplied via update before activation), and status `Draft`.
- Two `QualityTest` rows MUST NEVER share `(Code, Version)`. The database MUST enforce this with a unique index.

#### 2.1.6 Get / List Quality Tests

- The system MUST support paginated listing with filters by: code (exact or starts-with), name (contains), measurement kind, status, and active-only flag.
- The system MUST support sorting by code (default), name, version, and created date.

**Edge cases:**
- Creating a `Numeric` test with neither `Min` nor `Max` MUST return HTTP 400 with code `INVALID_ACCEPTANCE_CRITERIA`.
- Creating a `Boolean` test without `ExpectedValue` MUST return HTTP 400 with code `INVALID_ACCEPTANCE_CRITERIA`.
- Creating a test with a duplicate `(Code, Version)` MUST return HTTP 409 with code `DUPLICATE_QT_CODE_VERSION`.
- Activating a test whose acceptance-criteria payload fails kind-specific validation MUST return HTTP 409 with code `INVALID_ACCEPTANCE_CRITERIA`.
- Retiring an already-retired test MUST return HTTP 409 with code `INVALID_QT_STATUS_TRANSITION`.

### 2.2 Inspection Orders

#### 2.2.1 Create Inspection Order (manual)

- The system MUST support creating an inspection order with: a **trigger source** (`Manual`, `GoodsReceipt`, `ProductionOutput`), an optional source-reference (`SourceReferenceType` ∈ `{GoodsReceipt, ProductionOrder, None}` + `SourceReferenceId`), an optional **source-event ID** (for idempotency on consumer-driven creates — see §2.2.3), required `WarehouseId` (cross-service Inventory ref), optional notes, and one or more **inspection lines** (see §2.2.2).
- The system MUST auto-generate a unique inspection-order number following the format `QI-{YYYYMMDD}-{NNNN}` (e.g., `QI-20260523-0001`) via `ISequenceGenerator` sequence key `QI`. The sequential counter resets daily.
- The system MUST set the initial status to `Draft`.
- The system MUST validate `WarehouseId` via `IInventoryClient.GetWarehouseByIdAsync` (existing method, `CHG-ENH-007`). A 404 from Inventory MUST surface HTTP 400 with code `INVALID_WAREHOUSE`.
- The system MUST record `CreatedAtUtc` and `CreatedByUserId` on creation.
- The system MUST persist a `QualityEvent` row with `EventType = InspectionOrderCreated` and publish `QualityInspectionCreatedEvent` (§2.7.1) and `QualityEventOccurredEvent` (§2.7.5).

#### 2.2.2 Inspection Lines

- Each `InspectionLine` MUST specify: `QualityTestId` (a `QualityTest` in status `Active` at creation time — see §2.1.4), `ProductId` (cross-service Inventory ref), optional `BatchId` (required when the linked product has `RequiresBatchTracking = true` per `SDD-INV-001`), optional `LocationId`, `SampledQuantity` (decimal, ≥ 0; 0 represents "100% inspection — no destructive sample"), and optional notes.
- The system MUST permit adding, updating, and removing inspection lines only while the order is in `Draft` status. Attempting any line modification on a non-`Draft` order MUST return HTTP 409 with code `INSPECTION_ORDER_NOT_EDITABLE`.
- The system MUST require ≥ 1 inspection line before the order can transition to `InProgress`.
- The system MUST enforce that a single `InspectionOrder` does NOT contain duplicate `(QualityTestId, ProductId, BatchId)` tuples; duplicates MUST return HTTP 409 with code `DUPLICATE_INSPECTION_LINE`.
- The system MUST reject references to a `Retired` `QualityTest` at line-creation time with HTTP 409 `QT_RETIRED`.

#### 2.2.3 Inspection Order Status Machine

| From | To | Trigger | Rules |
|---|---|---|---|
| `Draft` | `InProgress` | `POST /api/v1/inspection-orders/{id}/start` | Order MUST have ≥ 1 inspection line. |
| `Draft` | `Cancelled` | `POST /api/v1/inspection-orders/{id}/cancel` | No `TestExecution` rows recorded against the order. |
| `InProgress` | `Completed` | `POST /api/v1/inspection-orders/{id}/complete` | **Every** inspection line MUST have ≥ 1 `TestExecution` row, and the **latest** execution per line MUST be one of `Passed`, `Failed`, `Inconclusive` (see §2.3.3). |
| `InProgress` | `Cancelled` | `POST /api/v1/inspection-orders/{id}/cancel` | No `TestExecution` rows recorded against the order (i.e., user must not have already produced results). |
| `Completed` | `Closed` | `POST /api/v1/inspection-orders/{id}/close` | Administrative close. |

- The system MUST enforce these transitions. Any invalid transition MUST return HTTP 409 with code `INVALID_INSPECTION_STATUS_TRANSITION` and a `detail` of the form `"Cannot transition inspection order from {from} to {to}."`.
- Cancellation of an order that has any `TestExecution` rows MUST return HTTP 409 with code `INVALID_INSPECTION_STATUS_TRANSITION` (`detail` clarifies the cause).
- The system MUST persist a `QualityEvent` row on every transition (event types: `InspectionOrderStarted`, `InspectionOrderCompleted`, `InspectionOrderClosed`, `InspectionOrderCancelled`) and publish a `QualityEventOccurredEvent`.
- On transition to `Completed`, the system MUST evaluate the **aggregate result** of the order: if **any** line's latest `TestExecution.Outcome = Failed`, the order's `Result` MUST be set to `Failed`; else if any line's latest is `Inconclusive`, the order's `Result` MUST be `Inconclusive`; else `Passed`. The aggregate `Result` MUST be persisted on the order and included in subsequent payloads. On `Failed` or `Inconclusive`, the system MUST publish `QualityInspectionFailedEvent` (§2.7.3) IN ADDITION to `QualityInspectionCompletedEvent` (§2.7.2). On `Passed`, only `QualityInspectionCompletedEvent` is published.

#### 2.2.4 Consumer-Driven Creation (Goods Receipt + Production Output)

> **Updated by CHG-FEAT-010 (2026-05-26).** The line-population step now joins the new
> `quality.ProductQualityTestRequirements` table to determine which tests apply to each
> product, replacing the v1 "associate every currently-Active QualityTest" Cartesian default.
> When zero requirement rows match for ALL inspectable lines on a goods-receipt event (or for
> the single produced product on a production-output event), the consumer MUST NOT create an
> `InspectionOrder` and MUST log an Information message with the source event identifier.

- A `GoodsReceiptCompletedEventConsumer` MUST consume `GoodsReceiptCompletedEvent` (existing event in `Warehouse.ServiceModel/Events/`, see `SDD-PURCH-001`). On each consumed event the consumer MUST:
  1. Identify all received lines whose `ProductId` corresponds to a `Product` with `RequiresInspection = true` (resolved via the typed `IInventoryClient` — note: `Product.RequiresInspection` is a Phase 2 reflective add to `SDD-INV-001`; OQ-2).
  2. If **no** matching lines exist, the consumer MUST exit silently (no inspection order is created).
  3. For each remaining inspectable line, query `ProductQualityTestRequirements` joined to `QualityTests` with the predicate `pqtr.ProductId == line.ProductId AND pqtr.IsActive == true AND (pqtr.RequiredOn == GoodsReceipt OR pqtr.RequiredOn == Both) AND qt.Status == Active`. The result set determines the `(ProductId, QualityTestId)` pairs to materialise as inspection lines (one line per matched `(ProductId, QualityTestId)` tuple, `BatchId = null` for the goods-receipt path).
  4. If the union of matched requirements across **all** inspectable receipt lines is empty, the consumer MUST log Information `"No active quality-test requirements for any inspectable line on GoodsReceipt {GoodsReceiptNumber}; skipping inspection order."` and exit without creating an `InspectionOrder`. (CHG-FEAT-010 B27.)
  5. Otherwise create **one** `InspectionOrder` with `TriggerSource = GoodsReceipt`, `SourceReferenceType = GoodsReceipt`, `SourceReferenceId = GoodsReceiptId`, `SourceEventId = "GoodsReceipt:{GoodsReceiptId}"` (used for idempotency — see §2.2.5), `WarehouseId` from the receipt, and the matched inspection lines.
  6. The consumer MUST automatically start the order (transition to `InProgress`) on the same database transaction if a configurable flag `Quality:AutoStartConsumerOrders` (default: `true`) is set.
- A `ProductionOutputInspectionConsumer` MUST consume `ProductionOutputEvent` (existing event, `SDD-PROD-001` §2.7.2). On each consumed event the consumer MUST:
  1. Resolve the `Product` via `IInventoryClient` and check `RequiresInspection`.
  2. If false, exit silently.
  3. Query `ProductQualityTestRequirements` joined to `QualityTests` with the predicate `pqtr.ProductId == evt.ProductId AND pqtr.IsActive == true AND (pqtr.RequiredOn == ProductionOutput OR pqtr.RequiredOn == Both) AND qt.Status == Active`.
  4. If no rows match, the consumer MUST log Information `"No active quality-test requirements for Product {ProductId} on ProductionOutput {ProductionOutputId}; skipping inspection order."` and exit without creating an `InspectionOrder`. (CHG-FEAT-010 B26.)
  5. Otherwise create **one** `InspectionOrder` with `TriggerSource = ProductionOutput`, `SourceReferenceType = ProductionOrder`, `SourceReferenceId = ProductionOrderId`, `SourceEventId = "ProductionOutput:{ProductionOutputId}"`, `WarehouseId` from the event, and **one** `InspectionLine` per matched `QualityTestId` (each with the produced `(ProductId, BatchId)`).
  6. The consumer MUST automatically start the order under the same flag as above.

#### 2.2.5 Consumer Idempotency

- The system MUST enforce idempotency on consumer-driven inspection-order creation via a unique filtered index on `(SourceEventId)` where `SourceEventId IS NOT NULL`. A consumer MUST:
  1. Pre-check via a `SELECT` on `SourceEventId`. If a row exists, the consumer MUST treat the message as already handled and return success without creating another order.
  2. Wrap the `SaveChangesAsync` in a try/catch for `DbUpdateException` on the unique-index violation, treating that violation as success (idempotent race).
- This mirrors the `SourceEventId` pattern introduced in `CHG-FEAT-008` §3.2 for the Inventory consumers.

#### 2.2.6 Get / List Inspection Orders

- The system MUST support retrieving a single inspection order by ID, including: header fields, all inspection lines with their latest `TestExecution` (when present), aggregate result, and trigger-source references.
- The system MUST support paginated listing with filters by status, trigger source, source-reference type / ID, warehouse ID, product ID, batch ID, result (`Passed`, `Failed`, `Inconclusive`, null), created-date range, and inspection-order number (exact or starts-with).
- The system MUST default to sorting by created date descending.
- A non-existent or hard-deleted order MUST return HTTP 404 with code `INSPECTION_ORDER_NOT_FOUND`.

**Edge cases:**
- Creating an inspection order with zero lines MUST be permitted in `Draft` status, but transitioning to `InProgress` MUST return HTTP 409 with code `INSPECTION_ORDER_REQUIRES_LINES`.
- Creating an inspection order with `BatchId` omitted on a `RequiresBatchTracking = true` product MUST return HTTP 400 with code `BATCH_REQUIRED`.
- Cancelling an `InProgress` order that already has a recorded `TestExecution` MUST return HTTP 409 with code `INVALID_INSPECTION_STATUS_TRANSITION`.
- Completing an `InProgress` order with any line missing a `TestExecution` MUST return HTTP 409 with code `INSPECTION_LINE_MISSING_EXECUTION`.
- Closing an already-closed order MUST return HTTP 409 with code `INVALID_INSPECTION_STATUS_TRANSITION`.
- A consumer-driven create with a `SourceEventId` that already exists MUST be a no-op success (200) and MUST NOT create a duplicate order.

### 2.3 Test Execution

#### 2.3.1 Record Test Execution

- The system MUST support recording a test execution against an inspection line via `POST /api/v1/inspection-orders/{orderId}/lines/{lineId}/executions`.
- The parent `InspectionOrder` MUST be in `InProgress` status. Recording against any other status MUST return HTTP 409 with code `INVALID_INSPECTION_STATUS_TRANSITION`.
- The request MUST specify exactly one of: `NumericValue` (decimal), `BooleanValue` (bool), or `VisualPassed` (bool) — and the chosen field MUST match the linked `QualityTest.MeasurementKind`. A mismatch MUST return HTTP 400 with code `EXECUTION_KIND_MISMATCH`.
- The request MAY include `Notes` (free text, max 2000 chars).
- The system MUST auto-evaluate the `Outcome` per §2.3.3 and persist a `TestExecution` row with: order ID, line ID, quality-test ID (snapshotted), measurement kind (snapshotted), the supplied value, `Outcome`, `ExecutedByUserId`, `ExecutedAtUtc`, optional notes.
- `TestExecution` rows MUST be **immutable** after insert. The system MUST NOT expose a PUT or PATCH endpoint for them. Re-tests MUST create new rows; UI surfaces the **latest** execution per line.
- The system MUST persist a `QualityEvent` row with `EventType = TestExecuted` and publish `QualityEventOccurredEvent`.

#### 2.3.2 Test Execution Outcomes

- For `MeasurementKind = Numeric`:
  - `Outcome = Passed` if `NumericValue` is within the test's `[Min, Max]` (inclusive), respecting whichever bounds are present.
  - `Outcome = Failed` if `NumericValue` is outside the bounds.
  - `Outcome = Inconclusive` MUST NOT be returned by automatic evaluation for numeric tests in v1.
- For `MeasurementKind = Boolean`:
  - `Outcome = Passed` if `BooleanValue` equals the test's `ExpectedValue`.
  - `Outcome = Failed` otherwise.
- For `MeasurementKind = Visual`:
  - `Outcome = Passed` if `VisualPassed = true`.
  - `Outcome = Failed` if `VisualPassed = false`.
  - The client MAY override the auto-evaluated outcome by sending `Outcome = Inconclusive` on a visual execution (only — numeric / boolean MUST NOT be overridable in v1). When the client sets `Outcome = Inconclusive`, the supplied `Notes` MUST be non-empty (this MUST return HTTP 400 with code `INCONCLUSIVE_REQUIRES_NOTES` if violated).

#### 2.3.3 Outcome enum

The `Outcome` enum MUST take exactly one of: `Passed`, `Failed`, `Inconclusive`.

**Edge cases:**
- Recording a numeric execution with a non-numeric request payload (e.g., `BooleanValue`) MUST return HTTP 400 with code `EXECUTION_KIND_MISMATCH`.
- Recording an execution for a line on a `Draft` inspection order MUST return HTTP 409 with code `INVALID_INSPECTION_STATUS_TRANSITION`.
- Recording an execution against a non-existent line MUST return HTTP 404 with code `INSPECTION_LINE_NOT_FOUND`.
- Recording an `Inconclusive` outcome on a Numeric or Boolean line MUST return HTTP 400 with code `INCONCLUSIVE_NOT_ALLOWED_FOR_KIND`.

### 2.4 Quality Holds

#### 2.4.1 Place Hold

- The system MUST support placing a quality hold via `POST /api/v1/quality-holds` with: required `ProductId` (Inventory cross-service), required `BatchId` (Inventory cross-service), required `WarehouseId`, optional `LocationId` (narrows hold to a single bin), required `Reason` (string, max 200 chars), optional `InspectionOrderId` (back-reference to the failing inspection), and optional `Notes`.
- The system MUST set the initial status to `Active`.
- The system MUST enforce that no other `Active` hold exists for the same `(ProductId, BatchId, WarehouseId, LocationId)` tuple (`LocationId IS NULL` is treated as a distinct value from any non-null location). Duplicate active holds MUST return HTTP 409 with code `DUPLICATE_ACTIVE_HOLD`.
- The system MUST validate `WarehouseId` and (when provided) `LocationId` via the existing `IInventoryClient` typed-HttpClient calls. Invalid references MUST return HTTP 400 with codes `INVALID_WAREHOUSE` / `INVALID_LOCATION`.
- The system MUST record `PlacedAtUtc` and `PlacedByUserId`.
- The system MUST persist a `QualityEvent` row with `EventType = QualityHoldPlaced` and publish `QualityHoldPlacedEvent` (§2.7.4) AND `QualityEventOccurredEvent`.

#### 2.4.2 Release Hold

- The system MUST support releasing a hold via `POST /api/v1/quality-holds/{id}/release` with an optional `ReleaseReason` (free text, max 500 chars).
- The hold MUST be in `Active` status. Releasing an already-`Released` hold MUST return HTTP 409 with code `INVALID_HOLD_STATUS_TRANSITION`.
- On release, the system MUST set status to `Released`, record `ReleasedAtUtc` and `ReleasedByUserId`, persist a `QualityEvent` row with `EventType = QualityHoldReleased`, and publish `QualityHoldReleasedEvent` AND `QualityEventOccurredEvent`.

#### 2.4.3 List / Get Holds

- The system MUST support paginated listing with filters by status (`Active` / `Released`), product ID, batch ID, warehouse ID, location ID, inspection-order ID, placed-date range, and placed-by user.
- The system MUST default to sorting by `PlacedAtUtc` descending.
- A non-existent hold MUST return HTTP 404 with code `HOLD_NOT_FOUND`.

#### 2.4.4 Hold Semantics — v1 Behavior (publish only)

- The Quality service v1 ONLY publishes the hold events; it does **not** read or update Inventory's stock-level / available-quantity tables. Inventory v1 does **not** consume `QualityHoldPlacedEvent`.
- **Consumer-side enforcement (resolved by CHG-FEAT-009).** Fulfillment's `PickListService.GenerateAsync` now pulls active-hold state from Quality.API via the new `GET /api/v1/quality-holds/active-check` endpoint and refuses pick-list generation with HTTP 409 / `PRODUCT_ON_QUALITY_HOLD` when any product line references a product on active hold in the SO's warehouse. The Quality service itself remains publish-only — Quality.API does not push state into other services. The pull pattern (`IQualityClient` typed HttpClient) was chosen over a push read-model per the architectural decision recorded in CHG-FEAT-009 §1. Other downstream consumers (Shipment release, Customer Return inbound flow, Inventory reservation pipeline) remain out of scope for v1.
- The `AdvisoryOnly` flag on `QualityHoldDto` is retained for backwards compatibility but no longer reflects reality for the pick-list path; it stays `true` in v1 of Quality.API. A future CHG may invert the flag once additional downstream consumers are wired.

**Edge cases:**
- Placing a hold on a non-existent batch MUST return HTTP 400 with code `INVALID_BATCH`.
- Placing a hold with both `WarehouseId` and `LocationId`, where the `LocationId` does not belong to the supplied `WarehouseId`, MUST return HTTP 400 with code `INVALID_LOCATION`.
- Releasing a hold that does not exist MUST return HTTP 404 with code `HOLD_NOT_FOUND`.
- Placing two identical holds in quick succession (race) MUST surface as exactly ONE persisted hold; the second attempt MUST return HTTP 409 with code `DUPLICATE_ACTIVE_HOLD` (enforced via a unique filtered index on `(ProductId, BatchId, WarehouseId, LocationId) WHERE Status = 'Active'`).

### 2.5 Quality Events

- The system MUST persist every operation that creates or transitions a quality entity to `quality.QualityEvents` as an immutable row with: `EventType`, `EntityType` (`QualityTest`, `InspectionOrder`, `InspectionLine`, `TestExecution`, `QualityHold`), `EntityId`, `UserId`, `OccurredAtUtc`, JSON `Payload` (snapshot of the relevant fields at event time), denormalized `InspectionOrderNumber` and `QualityTestCode` (when applicable, for fast EventLog UI display), and the ambient `CorrelationId`.
- Event types MUST include: `QualityTestCreated`, `QualityTestUpdated`, `QualityTestActivated`, `QualityTestRetired`, `QualityTestNewVersionCreated`, `InspectionOrderCreated`, `InspectionLineAdded`, `InspectionLineUpdated`, `InspectionLineRemoved`, `InspectionOrderStarted`, `InspectionOrderCompleted`, `InspectionOrderClosed`, `InspectionOrderCancelled`, `TestExecuted`, `QualityHoldPlaced`, `QualityHoldReleased`, `ProductQualityTestRequirementLinked` (CHG-FEAT-010), `ProductQualityTestRequirementUnlinked` (CHG-FEAT-010).
- The system MUST support paginated querying of quality events with filtering by event type, entity type, entity ID, user ID, inspection-order number, quality-test code, and date range. Default sort: `OccurredAtUtc` descending.
- The system MUST publish a `QualityEventOccurredEvent` (§2.7.5) via `IPublishEndpoint` after every successful `QualityEvent` insert. This event is consumed by the EventLog service (`SDD-EVTLOG-001`).

### 2.6 Idempotency (state-changing endpoints)

- Every state-changing endpoint MUST be safe under retry. The status machines themselves enforce this: a retried `start` against an already-`InProgress` inspection MUST return HTTP 409 `INVALID_INSPECTION_STATUS_TRANSITION` rather than re-emitting events.
- `TestExecution` records have surrogate primary keys generated server-side; clients MUST NOT supply them. A duplicate POST is treated as a NEW execution (immutable append-only). The UI / API consumers MUST deduplicate via the optional client-supplied `IdempotencyKey` header (Phase 2 implementation note — NOT a v1 hard requirement; OQ-5).
- Consumer-driven inspection-order creation is idempotent via `SourceEventId` (§2.2.5).

### 2.7 Inter-Service Event Contracts (MassTransit)

Event contracts MUST live in `src/Warehouse.ServiceModel/Events/` as `sealed record : ICorrelatedEvent` with `required` properties and a nullable `CorrelationId` (string) per the project-wide pattern (`SDD-INFRA-001` §2.5, `CHG-ENH-006`).

#### 2.7.1 QualityInspectionCreatedEvent

- Published when an `InspectionOrder` is created (manual or consumer-driven).
- Naming: `Quality.InspectionOrder.Created`.
- Contract:
  - `InspectionOrderId` (int)
  - `InspectionOrderNumber` (string)
  - `TriggerSource` (string: `Manual` / `GoodsReceipt` / `ProductionOutput`)
  - `SourceReferenceType` (string?)
  - `SourceReferenceId` (int?)
  - `WarehouseId` (int)
  - `CreatedByUserId` (int)
  - `CreatedAtUtc` (DateTime)
  - `CorrelationId` (string?)

#### 2.7.2 QualityInspectionCompletedEvent

- Published when an `InspectionOrder` transitions to `Completed` (regardless of aggregate result).
- Naming: `Quality.InspectionOrder.Completed`.
- Contract:
  - `InspectionOrderId` (int)
  - `InspectionOrderNumber` (string)
  - `Result` (string: `Passed` / `Failed` / `Inconclusive`)
  - `LineCount` (int)
  - `FailedLineCount` (int)
  - `CompletedByUserId` (int)
  - `CompletedAtUtc` (DateTime)
  - `CorrelationId` (string?)

#### 2.7.3 QualityInspectionFailedEvent

- Published IN ADDITION TO `QualityInspectionCompletedEvent` when the aggregate result is `Failed` or `Inconclusive`. Notification-only — no consumer wiring in v1.
- Naming: `Quality.InspectionOrder.Failed`.
- Contract:
  - `InspectionOrderId` (int)
  - `InspectionOrderNumber` (string)
  - `Result` (string: `Failed` / `Inconclusive`)
  - `FailedLineSnapshots` (read-only collection of `(QualityTestCode, ProductId, BatchId?, Outcome, NumericValue?, BooleanValue?, VisualPassed?, Notes?)`)
  - `CompletedAtUtc` (DateTime)
  - `CorrelationId` (string?)

#### 2.7.4 QualityHoldPlacedEvent / QualityHoldReleasedEvent

- Naming: `Quality.QualityHold.Placed` / `Quality.QualityHold.Released`.
- `QualityHoldPlacedEvent` contract:
  - `QualityHoldId` (int)
  - `ProductId` (int)
  - `BatchId` (int)
  - `WarehouseId` (int)
  - `LocationId` (int?)
  - `Reason` (string)
  - `InspectionOrderId` (int?)
  - `PlacedByUserId` (int)
  - `PlacedAtUtc` (DateTime)
  - `CorrelationId` (string?)
- `QualityHoldReleasedEvent` contract: same shape plus `ReleasedByUserId` (int), `ReleasedAtUtc` (DateTime), `ReleaseReason` (string?). `PlacedAtUtc` and `PlacedByUserId` are still included as snapshot fields.

#### 2.7.5 QualityEventOccurredEvent

- Published after every `QualityEvent` insert. Mirrors `ProductionEventOccurredEvent` for centralized event logging via `SDD-EVTLOG-001`.
- Naming: `Quality.QualityEvent.Occurred`.
- Contract:
  - `EventType` (string)
  - `EntityType` (string)
  - `EntityId` (int)
  - `UserId` (int)
  - `OccurredAtUtc` (DateTime)
  - `Payload` (string?, JSON)
  - `InspectionOrderNumber` (string?)
  - `QualityTestCode` (string?)
  - `CorrelationId` (string?)

All events above MUST set `CorrelationId` from the ambient `ICorrelationIdAccessor` before publish. Publishing MUST be fire-and-forget wrapped in try/catch with the exception logged via NLog structured templates; a publish failure MUST NOT roll back the database transaction (per `CLAUDE.md` §4 item 4).

---

## 3. Validation Rules

### 3.1 Quality Test

| # | Field | Rule | Error Code |
|---|---|---|---|
| V1 | Code | Optional on create (auto-generated via `QT` sequence when omitted). 1–40 characters when supplied. Alphanumeric + hyphens. Unique across `(Code, Version)`. | `INVALID_QT_CODE` / `DUPLICATE_QT_CODE_VERSION` |
| V2 | Name | Required. 1–200 characters. | `INVALID_QT_NAME` |
| V3 | Description | Optional. Max 2000 characters. | `INVALID_QT_DESCRIPTION` |
| V4 | MeasurementKind | Required. One of: `Numeric`, `Boolean`, `Visual`. Immutable after create. | `INVALID_MEASUREMENT_KIND` / `QT_FIELD_NOT_EDITABLE` |
| V5 | AcceptanceCriteria (Numeric) | Required. Must contain at least one of `Min` / `Max`. If both present, `Min ≤ Max`. `Target` (if present) must satisfy `Min ≤ Target ≤ Max`. `DecimalPlaces` 0–6. | `INVALID_ACCEPTANCE_CRITERIA` |
| V6 | AcceptanceCriteria (Boolean) | Required. Must contain `ExpectedValue` (`true` / `false`). | `INVALID_ACCEPTANCE_CRITERIA` |
| V7 | AcceptanceCriteria (Visual) | Must be the empty object `{}`. | `INVALID_ACCEPTANCE_CRITERIA` |
| V8 | UnitOfMeasure | Optional. Only meaningful when `MeasurementKind = Numeric`. Max 20 characters. | `INVALID_UOM` |
| V9 | Version | Auto-set on create (`1`) or on `new-version` (`prev + 1`). Immutable after row insert. | `QT_FIELD_NOT_EDITABLE` |
| V10 | Status | Auto-managed. Transitions only via status endpoints. | `INVALID_QT_STATUS_TRANSITION` |

### 3.2 Inspection Order

| # | Field | Rule | Error Code |
|---|---|---|---|
| V11 | TriggerSource | Required. One of: `Manual`, `GoodsReceipt`, `ProductionOutput`. | `INVALID_TRIGGER_SOURCE` |
| V12 | SourceReferenceType | Required when `TriggerSource != Manual`. One of: `GoodsReceipt`, `ProductionOrder`. | `INVALID_SOURCE_REFERENCE` |
| V13 | SourceReferenceId | Required when `SourceReferenceType` is set. Must be > 0. | `INVALID_SOURCE_REFERENCE` |
| V14 | SourceEventId | Optional on the API; required by consumers. Max 100 characters. Unique across all `InspectionOrder` rows where not null. | `INVALID_SOURCE_EVENT_ID` |
| V15 | WarehouseId | Required. Must reference an existing, active warehouse (cross-service: Inventory). | `INVALID_WAREHOUSE` |
| V16 | Notes | Optional. Max 2000 characters. | `INVALID_NOTES` |
| V17 | InspectionOrderNumber | Auto-generated. Unique. | `DUPLICATE_INSPECTION_ORDER_NUMBER` (internal — should not occur in normal operation) |

### 3.3 Inspection Line

| # | Field | Rule | Error Code |
|---|---|---|---|
| V18 | QualityTestId | Required. Must reference an `Active` `QualityTest` at creation time. | `QT_NOT_FOUND` / `QT_RETIRED` |
| V19 | ProductId | Required. Must reference an existing product (cross-service: Inventory). | `INVALID_INPUT_PRODUCT` |
| V20 | BatchId | Required when the linked product's `RequiresBatchTracking = true`. When supplied, must reference an active batch of that product. | `BATCH_REQUIRED` / `INVALID_BATCH` |
| V21 | LocationId | Optional. When provided, must reference a location within the parent inspection order's `WarehouseId`. | `INVALID_LOCATION` |
| V22 | SampledQuantity | Required. Must be ≥ 0. | `INVALID_QUANTITY` |
| V23 | Notes | Optional. Max 500 characters. | `INVALID_LINE_NOTES` |
| V24 | (cross-field) (QualityTestId, ProductId, BatchId) | Must be unique within the parent inspection order. | `DUPLICATE_INSPECTION_LINE` |

### 3.4 Test Execution

| # | Field | Rule | Error Code |
|---|---|---|---|
| V25 | InspectionOrderId | Required. Order must be in `InProgress` status. | `INSPECTION_ORDER_NOT_FOUND` / `INVALID_INSPECTION_STATUS_TRANSITION` |
| V26 | InspectionLineId | Required. Must reference an existing line within the parent order. | `INSPECTION_LINE_NOT_FOUND` |
| V27 | NumericValue | Required iff the linked test's `MeasurementKind = Numeric`. | `EXECUTION_KIND_MISMATCH` |
| V28 | BooleanValue | Required iff `MeasurementKind = Boolean`. | `EXECUTION_KIND_MISMATCH` |
| V29 | VisualPassed | Required iff `MeasurementKind = Visual`. | `EXECUTION_KIND_MISMATCH` |
| V30 | Outcome override | Permitted only when `MeasurementKind = Visual`. When `Outcome = Inconclusive`, `Notes` MUST be non-empty. | `INCONCLUSIVE_NOT_ALLOWED_FOR_KIND` / `INCONCLUSIVE_REQUIRES_NOTES` |
| V31 | Notes | Optional (except per V30). Max 2000 characters. | `INVALID_NOTES` |
| V32 | Immutability | After insert, no `PUT` / `PATCH` / `DELETE` is permitted on a `TestExecution` row. | (endpoint not exposed) |

### 3.5 Quality Hold

| # | Field | Rule | Error Code |
|---|---|---|---|
| V33 | ProductId | Required. Cross-service Inventory ref. | `INVALID_INPUT_PRODUCT` |
| V34 | BatchId | Required. Must reference an active batch of `ProductId`. | `INVALID_BATCH` |
| V35 | WarehouseId | Required. Active warehouse. | `INVALID_WAREHOUSE` |
| V36 | LocationId | Optional. When provided, must belong to `WarehouseId`. | `INVALID_LOCATION` |
| V37 | Reason | Required. 1–200 characters. | `INVALID_HOLD_REASON` |
| V38 | InspectionOrderId | Optional. When provided, must reference an existing `InspectionOrder`. | `INSPECTION_ORDER_NOT_FOUND` |
| V39 | Notes | Optional. Max 2000 characters. | `INVALID_NOTES` |
| V40 | (cross-field) (ProductId, BatchId, WarehouseId, LocationId) | Must be unique across active holds (unique filtered index on `Status = Active`). | `DUPLICATE_ACTIVE_HOLD` |
| V41 | ReleaseReason | Optional on release. Max 500 characters. | `INVALID_RELEASE_REASON` |

### 3.6 State-Based Rules (cross-cutting)

| # | Rule | Error Code |
|---|---|---|
| V42 | Quality test acceptance criteria can be modified only while status = `Draft`. | `QT_NOT_EDITABLE` |
| V43 | Quality test status transitions follow §2.1.4. | `INVALID_QT_STATUS_TRANSITION` |
| V44 | A `Retired` quality test MUST NOT be referenced by newly created inspection lines. | `QT_RETIRED` |
| V45 | Inspection order header and line edits permitted only while status = `Draft`. | `INSPECTION_ORDER_NOT_EDITABLE` |
| V46 | Inspection order status transitions follow §2.2.3. | `INVALID_INSPECTION_STATUS_TRANSITION` |
| V47 | Inspection order MUST have ≥ 1 line before transitioning to `InProgress`. | `INSPECTION_ORDER_REQUIRES_LINES` |
| V48 | Inspection order MAY transition to `Completed` only when every line has ≥ 1 `TestExecution`. | `INSPECTION_LINE_MISSING_EXECUTION` |
| V49 | Inspection order cannot be cancelled when ≥ 1 `TestExecution` exists. | `INVALID_INSPECTION_STATUS_TRANSITION` |
| V50 | `TestExecution` rows are immutable after insert. | (no update endpoint) |
| V51 | Hold status transitions follow §2.4.1 / §2.4.2 (only `Active → Released`). | `INVALID_HOLD_STATUS_TRANSITION` |
| V52 | Only one `Active` hold may exist per `(ProductId, BatchId, WarehouseId, LocationId)` tuple. | `DUPLICATE_ACTIVE_HOLD` |

---

## 4. Error Rules

All error responses MUST use ProblemDetails (RFC 7807) with `title` = machine code (SCREAMING_SNAKE_CASE), `detail` = developer English, `type` = `https://warehouse.local/errors/{code}`. Validation responses MUST use the customized FluentValidation factory (error codes in the `errors` dictionary, per `CHG-ENH-005`). Every code below MUST be present as a constant in `src/Warehouse.Common/ErrorCodes/QualityErrorCodes.cs` and have a matching `errors.<CODE>` entry in `frontend/src/shared/i18n/locales/{en,bg}.ts` (Phase 2 work).

| # | Condition | HTTP Status | Error Code | Message (detail) |
|---|---|---|---|---|
| **Quality Test errors** | | | | |
| E1 | Quality test not found | 404 | `QT_NOT_FOUND` | Quality test not found. |
| E2 | Quality test not editable (not Draft) | 409 | `QT_NOT_EDITABLE` | Quality test can only be edited in Draft status. Create a new version instead. |
| E3 | Quality test field is immutable after creation | 400 | `QT_FIELD_NOT_EDITABLE` | The requested field cannot be changed after creation. |
| E4 | Invalid quality test status transition | 409 | `INVALID_QT_STATUS_TRANSITION` | Cannot transition quality test from {from} to {to}. |
| E5 | Quality test is retired | 409 | `QT_RETIRED` | Cannot reference a retired quality test on a new inspection line. |
| E6 | Duplicate (code, version) | 409 | `DUPLICATE_QT_CODE_VERSION` | A quality test with this code and version already exists. |
| E7 | Invalid acceptance criteria | 400 | `INVALID_ACCEPTANCE_CRITERIA` | Acceptance criteria are invalid for the test's measurement kind. |
| E8 | Invalid measurement kind | 400 | `INVALID_MEASUREMENT_KIND` | Measurement kind must be Numeric, Boolean, or Visual. |
| **Inspection Order errors** | | | | |
| E9 | Inspection order not found | 404 | `INSPECTION_ORDER_NOT_FOUND` | Inspection order not found. |
| E10 | Inspection line not found | 404 | `INSPECTION_LINE_NOT_FOUND` | Inspection line not found on this order. |
| E11 | Inspection order not editable (not Draft) | 409 | `INSPECTION_ORDER_NOT_EDITABLE` | Inspection order can only be edited in Draft status. |
| E12 | Invalid inspection status transition | 409 | `INVALID_INSPECTION_STATUS_TRANSITION` | Cannot transition inspection order from {from} to {to}. |
| E13 | Inspection order has no lines | 409 | `INSPECTION_ORDER_REQUIRES_LINES` | Inspection order must have at least one line before it can be started. |
| E14 | Inspection line missing execution | 409 | `INSPECTION_LINE_MISSING_EXECUTION` | Every inspection line must have at least one test execution before completion. |
| E15 | Duplicate inspection line | 409 | `DUPLICATE_INSPECTION_LINE` | An inspection line with this quality test, product, and batch already exists on this order. |
| E16 | Invalid trigger source | 400 | `INVALID_TRIGGER_SOURCE` | Trigger source must be Manual, GoodsReceipt, or ProductionOutput. |
| E17 | Invalid source reference | 400 | `INVALID_SOURCE_REFERENCE` | Source reference type and ID are required when trigger source is not Manual. |
| E18 | Invalid source event ID | 400 | `INVALID_SOURCE_EVENT_ID` | Source event ID must be ≤ 100 characters. |
| **Test Execution errors** | | | | |
| E19 | Execution kind mismatch | 400 | `EXECUTION_KIND_MISMATCH` | The provided value does not match the test's measurement kind. |
| E20 | Inconclusive not allowed for this kind | 400 | `INCONCLUSIVE_NOT_ALLOWED_FOR_KIND` | Inconclusive outcome is only permitted for Visual tests. |
| E21 | Inconclusive requires notes | 400 | `INCONCLUSIVE_REQUIRES_NOTES` | Notes are required when recording an Inconclusive outcome. |
| **Quality Hold errors** | | | | |
| E22 | Hold not found | 404 | `HOLD_NOT_FOUND` | Quality hold not found. |
| E23 | Duplicate active hold | 409 | `DUPLICATE_ACTIVE_HOLD` | An active hold already exists for this product, batch, warehouse, and location. |
| E24 | Invalid hold status transition | 409 | `INVALID_HOLD_STATUS_TRANSITION` | Cannot transition hold from {from} to {to}. |
| E25 | Invalid hold reason | 400 | `INVALID_HOLD_REASON` | Hold reason must be 1–200 characters. |
| E26 | Invalid release reason | 400 | `INVALID_RELEASE_REASON` | Release reason must be ≤ 500 characters. |
| **Cross-service / shared** | | | | |
| E27 | Invalid input product reference | 400 | `INVALID_INPUT_PRODUCT` | The specified product does not exist or is inactive. |
| E28 | Invalid batch reference | 400 | `INVALID_BATCH` | The specified batch does not exist or does not belong to the supplied product. |
| E29 | Batch required | 400 | `BATCH_REQUIRED` | A batch ID is required for products with batch tracking enabled. |
| E30 | Invalid warehouse reference | 400 | `INVALID_WAREHOUSE` | The specified warehouse does not exist or is inactive. |
| E31 | Invalid location reference | 400 | `INVALID_LOCATION` | The specified location does not exist or does not belong to the warehouse. |
| E32 | Invalid quantity | 400 | `INVALID_QUANTITY` | Quantity must be ≥ 0. |
| E33 | Inventory service unavailable (Polly circuit open) | 503 | `SERVICE_UNAVAILABLE` | The Inventory service is temporarily unavailable. Please retry. |
| **Common** | | | | |
| E34 | Validation failure (field-level) | 400 | `VALIDATION_ERROR` | One or more fields are invalid. (ProblemDetails with field errors and codes in `errors` dictionary) |
| E35 | Insufficient permissions | 403 | `FORBIDDEN` | You do not have permission to perform this action. |
| E36 | Unauthenticated | 401 | `UNAUTHORIZED` | Authentication is required. |
| E37 | Generic not-found (text fields) | 400 | `INVALID_QT_CODE` / `INVALID_QT_NAME` / `INVALID_QT_DESCRIPTION` / `INVALID_UOM` / `INVALID_NOTES` / `INVALID_LINE_NOTES` | (field-specific message). |

ProblemDetails envelope:

```json
{
  "type": "https://warehouse.local/errors/{error-code}",
  "title": "{ERROR_CODE}",
  "status": 409,
  "detail": "Human-readable description.",
  "instance": "/api/v1/inspection-orders/{id}",
  "errors": {}
}
```

---

## 5. Versioning Notes

- **v1 — Initial specification (2026-05-23)**
  - Quality test definitions with three measurement kinds (Numeric, Boolean, Visual), status machine `Draft → Active → Retired`, and `(Code, Version)` versioning model.
  - Inspection orders with status machine `Draft → InProgress → Completed → Closed → Cancelled`, manual + consumer-driven creation.
  - Immutable test executions with auto-evaluation against acceptance criteria.
  - Quality holds (publish-only — Inventory / Fulfillment consumer side deferred to follow-up CHG).
  - Immutable `QualityEvents` audit log with `QualityEventOccurredEvent` publishing to EventLog.
  - MassTransit consumers: `GoodsReceiptCompletedEventConsumer` (Purchasing) and `ProductionOutputInspectionConsumer` (Production), both enforcing idempotency via `SourceEventId` and a unique filtered index — same pattern as `CHG-FEAT-008`.
  - New `QI` sequence key in `SDD-INFRA-003` (`QI-{YYYYMMDD}-{NNNN}`, daily reset, 4-digit padding) and optional `QT` sequence key for auto-generated test codes (`QT-{NNNNNN}`, never reset, 6-digit padding).
  - New `src/Warehouse.Common/ErrorCodes/QualityErrorCodes.cs` constants file with all `QUAL_*` and shared cross-service codes used here.
  - New event contracts in `src/Warehouse.ServiceModel/Events/`: `QualityInspectionCreatedEvent`, `QualityInspectionCompletedEvent`, `QualityInspectionFailedEvent`, `QualityHoldPlacedEvent`, `QualityHoldReleasedEvent`, `QualityEventOccurredEvent`.
  - ProblemDetails error responses, JWT/RBAC authorization with permissions `quality-tests:{read,create,update,delete}`, `quality-inspections:{read,create,update}`, `quality-holds:{read,create,release}`, `quality-events:read`. Correlation-ID propagation on every published event.
  - **Non-breaking** (new service, no existing surface). Any future change that renames event fields, removes a status, or changes the acceptance-criteria envelope is **breaking** and MUST bump to `v2`.

---

## 6. Test Plan

Every MUST and SHOULD rule above maps to at least one test below. Tests MUST reference this spec via `[Category("SDD-QUAL-001")]`.

### 6.1 Unit Tests — `QualityTestServiceTests`

- `CreateAsync_ValidNumericRequest_ReturnsCreatedTestWithDraftStatus` [Unit]
- `CreateAsync_ValidBooleanRequest_ReturnsCreatedTest` [Unit]
- `CreateAsync_ValidVisualRequest_ReturnsCreatedTest` [Unit]
- `CreateAsync_WithoutCode_AutoGeneratesCodeViaSequenceGenerator` [Unit]
- `CreateAsync_NumericWithoutMinOrMax_ReturnsInvalidAcceptanceCriteria` [Unit]
- `CreateAsync_NumericWithMinGreaterThanMax_ReturnsInvalidAcceptanceCriteria` [Unit]
- `CreateAsync_NumericWithTargetOutsideBounds_ReturnsInvalidAcceptanceCriteria` [Unit]
- `CreateAsync_BooleanWithoutExpectedValue_ReturnsInvalidAcceptanceCriteria` [Unit]
- `CreateAsync_VisualWithNonEmptyCriteria_ReturnsInvalidAcceptanceCriteria` [Unit]
- `CreateAsync_DuplicateCodeAndVersion_ReturnsDuplicateQtCodeVersion` [Unit]
- `UpdateAsync_DraftTest_AllowsAcceptanceCriteriaChange` [Unit]
- `UpdateAsync_ActiveTest_ReturnsQtNotEditable` [Unit]
- `UpdateAsync_AttemptToChangeCode_ReturnsQtFieldNotEditable` [Unit]
- `UpdateAsync_AttemptToChangeMeasurementKind_ReturnsQtFieldNotEditable` [Unit]
- `ActivateAsync_DraftWithValidCriteria_TransitionsToActive` [Unit]
- `ActivateAsync_DraftWithInvalidCriteria_ReturnsInvalidAcceptanceCriteria` [Unit]
- `ActivateAsync_AlreadyActive_ReturnsInvalidQtStatusTransition` [Unit]
- `RetireAsync_ActiveTest_TransitionsToRetired` [Unit]
- `RetireAsync_DraftTest_TransitionsToRetired` [Unit]
- `RetireAsync_AlreadyRetired_ReturnsInvalidQtStatusTransition` [Unit]
- `CreateNewVersionAsync_OfActiveTest_CreatesDraftWithIncrementedVersion` [Unit]
- `CreateNewVersionAsync_PreservesCodeAcrossVersions` [Unit]
- `GetByIdAsync_NonExistent_ReturnsQtNotFound` [Unit]
- `SearchAsync_FilterByStatus_ReturnsOnlyMatchingTests` [Unit]
- `SearchAsync_DefaultSort_SortsByCodeAscending` [Unit]

### 6.2 Unit Tests — `InspectionOrderServiceTests`

- `CreateAsync_ManualOrder_ReturnsCreatedOrderWithDraftStatus` [Unit]
- `CreateAsync_GeneratesInspectionOrderNumberFromQiSequence` [Unit]
- `CreateAsync_InvalidWarehouse_ReturnsInvalidWarehouse` [Unit]
- `CreateAsync_InventoryClientCircuitOpen_ReturnsServiceUnavailable` [Unit]
- `CreateAsync_NonManualWithoutSourceReference_ReturnsInvalidSourceReference` [Unit]
- `AddLineAsync_DraftOrder_AddsLineSuccessfully` [Unit]
- `AddLineAsync_RetiredQualityTest_ReturnsQtRetired` [Unit]
- `AddLineAsync_DuplicateTuple_ReturnsDuplicateInspectionLine` [Unit]
- `AddLineAsync_BatchTrackedProductWithoutBatch_ReturnsBatchRequired` [Unit]
- `AddLineAsync_NonDraftOrder_ReturnsInspectionOrderNotEditable` [Unit]
- `AddLineAsync_LocationFromDifferentWarehouse_ReturnsInvalidLocation` [Unit]
- `UpdateLineAsync_NonDraftOrder_ReturnsInspectionOrderNotEditable` [Unit]
- `RemoveLineAsync_DraftOrder_RemovesSuccessfully` [Unit]
- `StartAsync_DraftOrderWithLines_TransitionsToInProgress_AndPublishesQualityInspectionCreatedEvent` [Unit]
- `StartAsync_DraftOrderWithoutLines_ReturnsInspectionOrderRequiresLines` [Unit]
- `StartAsync_AlreadyInProgress_ReturnsInvalidInspectionStatusTransition` [Unit]
- `CompleteAsync_AllLinesExecuted_TransitionsToCompleted_AggregatesResultAsPassed` [Unit]
- `CompleteAsync_AnyFailedLine_AggregatesResultAsFailed_PublishesQualityInspectionFailedEvent` [Unit]
- `CompleteAsync_AnyInconclusiveLine_AggregatesResultAsInconclusive_PublishesQualityInspectionFailedEvent` [Unit]
- `CompleteAsync_MissingExecutionOnLine_ReturnsInspectionLineMissingExecution` [Unit]
- `CompleteAsync_DraftOrder_ReturnsInvalidInspectionStatusTransition` [Unit]
- `CloseAsync_CompletedOrder_TransitionsToClosed` [Unit]
- `CloseAsync_InProgressOrder_ReturnsInvalidInspectionStatusTransition` [Unit]
- `CancelAsync_DraftOrderWithoutExecutions_TransitionsToCancelled` [Unit]
- `CancelAsync_InProgressOrderWithExecutions_ReturnsInvalidInspectionStatusTransition` [Unit]
- `CancelAsync_CompletedOrder_ReturnsInvalidInspectionStatusTransition` [Unit]
- `GetByIdAsync_NonExistent_ReturnsInspectionOrderNotFound` [Unit]
- `SearchAsync_FilterByStatusAndTrigger_ReturnsMatchingOrders` [Unit]
- `SearchAsync_DefaultSort_SortsByCreatedDateDescending` [Unit]

### 6.3 Unit Tests — `TestExecutionServiceTests`

- `Record_NumericValueWithinBounds_AutoEvaluatesAsPassed` [Unit]
- `Record_NumericValueAboveMax_AutoEvaluatesAsFailed` [Unit]
- `Record_NumericValueBelowMin_AutoEvaluatesAsFailed` [Unit]
- `Record_NumericValueOnInclusiveBound_AutoEvaluatesAsPassed` [Unit]
- `Record_BooleanMatchingExpected_AutoEvaluatesAsPassed` [Unit]
- `Record_BooleanNotMatchingExpected_AutoEvaluatesAsFailed` [Unit]
- `Record_VisualPassedTrue_AutoEvaluatesAsPassed` [Unit]
- `Record_VisualPassedFalse_AutoEvaluatesAsFailed` [Unit]
- `Record_VisualWithInconclusiveAndNotes_PersistsInconclusive` [Unit]
- `Record_VisualWithInconclusiveWithoutNotes_ReturnsInconclusiveRequiresNotes` [Unit]
- `Record_NumericWithInconclusive_ReturnsInconclusiveNotAllowedForKind` [Unit]
- `Record_BooleanWithInconclusive_ReturnsInconclusiveNotAllowedForKind` [Unit]
- `Record_NumericKindWithBooleanValue_ReturnsExecutionKindMismatch` [Unit]
- `Record_BooleanKindWithNumericValue_ReturnsExecutionKindMismatch` [Unit]
- `Record_VisualKindWithNumericValue_ReturnsExecutionKindMismatch` [Unit]
- `Record_OrderInDraft_ReturnsInvalidInspectionStatusTransition` [Unit]
- `Record_OrderCompleted_ReturnsInvalidInspectionStatusTransition` [Unit]
- `Record_NonExistentLine_ReturnsInspectionLineNotFound` [Unit]
- `Record_PersistsImmutableRow_AndPublishesQualityEventOccurredEvent` [Unit]
- `Record_PublishesQualityEventOccurredEvent_WithCorrelationId` [Unit]
- `Record_AppendsNewExecutionWithoutMutatingPrevious` [Unit]
- `Record_LineLinkedToRetiredTest_StillAllowsExecution` [Unit]

### 6.4 Unit Tests — `QualityHoldServiceTests`

- `Place_ValidRequest_PersistsHoldAndPublishesQualityHoldPlacedEvent` [Unit]
- `Place_DuplicateActiveHoldSameTuple_ReturnsDuplicateActiveHold` [Unit]
- `Place_DuplicateActiveHoldWithDifferentLocation_Succeeds` [Unit]
- `Place_InvalidBatch_ReturnsInvalidBatch` [Unit]
- `Place_InvalidWarehouse_ReturnsInvalidWarehouse` [Unit]
- `Place_LocationFromDifferentWarehouse_ReturnsInvalidLocation` [Unit]
- `Place_PublishesQualityHoldPlacedEvent_WithCorrelationId` [Unit]
- `Release_ActiveHold_TransitionsToReleased_AndPublishesQualityHoldReleasedEvent` [Unit]
- `Release_AlreadyReleased_ReturnsInvalidHoldStatusTransition` [Unit]
- `Release_NonExistent_ReturnsHoldNotFound` [Unit]
- `Release_PublishesQualityHoldReleasedEvent_WithCorrelationId` [Unit]
- `Search_FilterByStatusAndProduct_ReturnsMatchingHolds` [Unit]
- `Search_DefaultSort_SortsByPlacedAtDescending` [Unit]

### 6.5 Unit Tests — `QualityEventServiceTests`

- `RecordEventAsync_ValidEvent_PersistsRowAndPublishesQualityEventOccurredEvent` [Unit]
- `RecordEventAsync_PublishesEventWithCorrelationId` [Unit]
- `RecordEventAsync_DenormalizesInspectionOrderNumberAndTestCode` [Unit]
- `Search_ByEventType_ReturnsMatchingEvents` [Unit]
- `Search_ByEntityTypeAndId_ReturnsMatchingEvents` [Unit]
- `Search_ByDateRange_ReturnsMatchingEvents` [Unit]
- `Search_ByInspectionOrderNumber_ReturnsMatchingEvents` [Unit]
- `Search_DefaultSort_SortsByOccurredAtDescending` [Unit]

### 6.6 Unit Tests — Consumers

- `GoodsReceiptCompletedEventConsumer_ProductWithoutInspectionFlag_ExitsSilently` [Unit]
- `GoodsReceiptCompletedEventConsumer_ProductWithInspectionFlag_CreatesInspectionOrderWithGoodsReceiptTrigger` [Unit]
- `GoodsReceiptCompletedEventConsumer_MultipleInspectableLines_CreatesSingleOrderWithMultipleLines` [Unit]
- `GoodsReceiptCompletedEventConsumer_DuplicateSourceEventId_TreatedAsSuccess_NoDuplicateOrder` [Unit]
- `GoodsReceiptCompletedEventConsumer_DbUpdateExceptionOnSourceEventIdRace_TreatedAsSuccess` [Unit]
- `GoodsReceiptCompletedEventConsumer_AutoStartFlagTrue_TransitionsCreatedOrderToInProgress` [Unit]
- `GoodsReceiptCompletedEventConsumer_AutoStartFlagFalse_LeavesOrderAsDraft` [Unit]
- `GoodsReceiptCompletedEventConsumer_PropagatesInboundCorrelationId` [Unit]
- `ProductionOutputInspectionConsumer_ProductWithoutInspectionFlag_ExitsSilently` [Unit]
- `ProductionOutputInspectionConsumer_ProductWithInspectionFlag_CreatesOrderWithProductionOutputTrigger` [Unit]
- `ProductionOutputInspectionConsumer_DuplicateSourceEventId_TreatedAsSuccess_NoDuplicateOrder` [Unit]
- `ProductionOutputInspectionConsumer_PropagatesInboundCorrelationId` [Unit]

### 6.7 Unit Tests — FluentValidation request validators

- `CreateQualityTestRequestValidator_MissingName_Fails` [Unit]
- `CreateQualityTestRequestValidator_InvalidMeasurementKind_Fails` [Unit]
- `CreateQualityTestRequestValidator_NumericKindMissingBounds_Fails` [Unit]
- `CreateQualityTestRequestValidator_NumericKindMinGreaterThanMax_Fails` [Unit]
- `CreateQualityTestRequestValidator_BooleanKindMissingExpectedValue_Fails` [Unit]
- `CreateQualityTestRequestValidator_VisualKindWithCriteriaPayload_Fails` [Unit]
- `CreateInspectionOrderRequestValidator_MissingWarehouse_Fails` [Unit]
- `CreateInspectionOrderRequestValidator_InvalidTriggerSource_Fails` [Unit]
- `CreateInspectionOrderRequestValidator_NonManualWithoutSourceReference_Fails` [Unit]
- `AddInspectionLineRequestValidator_MissingQualityTestId_Fails` [Unit]
- `AddInspectionLineRequestValidator_NegativeSampledQuantity_Fails` [Unit]
- `RecordTestExecutionRequestValidator_AllValueFieldsMissing_Fails` [Unit]
- `RecordTestExecutionRequestValidator_MoreThanOneValueField_Fails` [Unit]
- `PlaceQualityHoldRequestValidator_MissingReason_Fails` [Unit]
- `PlaceQualityHoldRequestValidator_ReasonOver200Chars_Fails` [Unit]
- `PlaceQualityHoldRequestValidator_MissingBatchId_Fails` [Unit]
- `ReleaseQualityHoldRequestValidator_ReleaseReasonOver500Chars_Fails` [Unit]

### 6.8 Integration Tests — `QualityTestsControllerTests`

- `CreateQualityTest_ValidPayload_Returns201` [Integration]
- `CreateQualityTest_InvalidAcceptanceCriteria_Returns400ProblemDetails` [Integration]
- `CreateQualityTest_DuplicateCodeAndVersion_Returns409` [Integration]
- `CreateQualityTest_Unauthenticated_Returns401` [Integration]
- `CreateQualityTest_MissingPermission_Returns403` [Integration]
- `GetQualityTest_ExistingId_Returns200` [Integration]
- `GetQualityTest_NonExistent_Returns404` [Integration]
- `UpdateQualityTest_DraftStatus_Returns200` [Integration]
- `UpdateQualityTest_ActiveStatus_Returns409QtNotEditable` [Integration]
- `ActivateQualityTest_ValidDraft_Returns200` [Integration]
- `RetireQualityTest_Active_Returns200` [Integration]
- `CreateNewVersion_OfActiveTest_Returns201WithIncrementedVersion` [Integration]
- `ListQualityTests_DefaultSort_SortsByCodeAscending` [Integration]

### 6.9 Integration Tests — `InspectionOrdersControllerTests`

- `CreateInspectionOrder_ManualValidPayload_Returns201` [Integration]
- `CreateInspectionOrder_GeneratesInspectionNumberWithQiPrefix` [Integration]
- `CreateInspectionOrder_InvalidWarehouse_Returns400` [Integration]
- `CreateInspectionOrder_MissingPermission_Returns403` [Integration]
- `GetInspectionOrder_ExistingId_Returns200WithLinesAndLatestExecutions` [Integration]
- `GetInspectionOrder_NonExistentId_Returns404` [Integration]
- `AddLine_DraftOrder_Returns201` [Integration]
- `AddLine_RetiredQualityTest_Returns409QtRetired` [Integration]
- `AddLine_DuplicateTuple_Returns409DuplicateInspectionLine` [Integration]
- `AddLine_BatchTrackedProductWithoutBatch_Returns400BatchRequired` [Integration]
- `AddLine_NonDraftOrder_Returns409InspectionOrderNotEditable` [Integration]
- `StartInspection_DraftWithLines_Returns200_AndPublishesQualityInspectionCreatedEvent` [Integration]
- `StartInspection_DraftWithoutLines_Returns409InspectionOrderRequiresLines` [Integration]
- `CompleteInspection_AllLinesPassed_Returns200_PublishesCompletedEventOnly` [Integration]
- `CompleteInspection_AnyLineFailed_Returns200_PublishesCompletedAndFailedEvents` [Integration]
- `CompleteInspection_MissingExecutionOnLine_Returns409InspectionLineMissingExecution` [Integration]
- `CloseInspection_Completed_Returns200` [Integration]
- `CancelInspection_DraftWithoutExecutions_Returns200` [Integration]
- `CancelInspection_InProgressWithExecutions_Returns409` [Integration]
- `SearchInspectionOrders_ByStatusAndTrigger_Returns200WithFilteredResults` [Integration]
- `SearchInspectionOrders_Pagination_ReturnsCorrectPage` [Integration]

### 6.10 Integration Tests — `TestExecutionsControllerTests`

- `RecordExecution_NumericPassed_Returns201_AndPersistsImmutableRow` [Integration]
- `RecordExecution_NumericFailed_Returns201_WithFailedOutcome` [Integration]
- `RecordExecution_BooleanMatchingExpected_Returns201Passed` [Integration]
- `RecordExecution_VisualWithInconclusiveAndNotes_Returns201Inconclusive` [Integration]
- `RecordExecution_VisualWithInconclusiveWithoutNotes_Returns400` [Integration]
- `RecordExecution_NumericWithInconclusiveOverride_Returns400` [Integration]
- `RecordExecution_KindMismatch_Returns400ExecutionKindMismatch` [Integration]
- `RecordExecution_DraftOrder_Returns409InvalidInspectionStatusTransition` [Integration]
- `RecordExecution_NonExistentLine_Returns404` [Integration]
- `RecordExecution_SecondExecutionOnSameLine_AppendsNewRow_KeepsPreviousImmutable` [Integration]
- `RecordExecution_PublishesQualityEventOccurredEvent_WithCorrelationId` [Integration]

### 6.11 Integration Tests — `QualityHoldsControllerTests`

- `PlaceHold_ValidPayload_Returns201_AndPublishesQualityHoldPlacedEvent` [Integration]
- `PlaceHold_DuplicateActiveSameTuple_Returns409DuplicateActiveHold` [Integration]
- `PlaceHold_DuplicateActiveDifferentLocation_Returns201` [Integration]
- `PlaceHold_InvalidBatch_Returns400` [Integration]
- `PlaceHold_LocationNotInWarehouse_Returns400InvalidLocation` [Integration]
- `ReleaseHold_ActiveHold_Returns200_AndPublishesQualityHoldReleasedEvent` [Integration]
- `ReleaseHold_AlreadyReleased_Returns409InvalidHoldStatusTransition` [Integration]
- `ReleaseHold_NonExistent_Returns404HoldNotFound` [Integration]
- `ListHolds_FilterByStatus_Returns200WithFilteredResults` [Integration]
- `ListHolds_Pagination_ReturnsCorrectPage` [Integration]

### 6.12 Integration Tests — `QualityEventsControllerTests`

- `ListEvents_ByEventType_Returns200` [Integration]
- `ListEvents_ByEntityTypeAndId_Returns200` [Integration]
- `ListEvents_ByInspectionOrderNumber_Returns200` [Integration]
- `ListEvents_ByDateRange_Returns200` [Integration]
- `ListEvents_Pagination_ReturnsCorrectPage` [Integration]

### 6.13 Integration Tests — Consumers

- `GoodsReceiptCompletedEventConsumer_HappyPath_CreatesInspectionOrderAndStartsIt` [Integration]
- `GoodsReceiptCompletedEventConsumer_NoInspectableProducts_NoOrderCreated` [Integration]
- `GoodsReceiptCompletedEventConsumer_DuplicateSourceEventId_NoDuplicateOrder` [Integration]
- `GoodsReceiptCompletedEventConsumer_PropagatesCorrelationIdToCreatedEvent` [Integration]
- `ProductionOutputInspectionConsumer_HappyPath_CreatesInspectionOrderAndStartsIt` [Integration]
- `ProductionOutputInspectionConsumer_DuplicateSourceEventId_NoDuplicateOrder` [Integration]
- `ProductionOutputInspectionConsumer_PropagatesCorrelationIdToCreatedEvent` [Integration]

### 6.14 Integration Tests — Migration / Schema

- `QualityDbContext_AppliesAllMigrations_OnEmptyDatabase` [Integration]
- `InspectionOrder_UniqueSourceEventIdFilteredIndex_PreventsDuplicates` [Integration]
- `QualityHold_UniqueActiveTupleFilteredIndex_PreventsDuplicateActiveHolds` [Integration]
- `QualityTest_UniqueCodeVersionIndex_PreventsDuplicates` [Integration]

### 6.15 Integration Tests — Health

- `GetHealthLiveness_Returns200` [Integration]
- `GetHealthReadiness_DbAndRabbitUp_Returns200` [Integration]
- `GetHealthReadiness_RabbitDown_Returns503` [Integration]

---

## 7. Detailed Design

### 7.1 API Endpoints

| Method | Route | Description | Auth | Permission | Success / Error |
|---|---|---|---|---|---|
| **Quality Tests** | | | | | |
| POST | `/api/v1/quality-tests` | Create QualityTest (Draft) | Yes | `quality-tests:create` | 201 / 400, 409 |
| GET | `/api/v1/quality-tests` | List/search quality tests (paginated) | Yes | `quality-tests:read` | 200 |
| GET | `/api/v1/quality-tests/{id:int}` | Get by ID | Yes | `quality-tests:read` | 200 / 404 `QT_NOT_FOUND` |
| PUT | `/api/v1/quality-tests/{id:int}` | Update (Draft only) | Yes | `quality-tests:update` | 200 / 400, 409 |
| POST | `/api/v1/quality-tests/{id:int}/activate` | Draft → Active | Yes | `quality-tests:update` | 200 / 409 |
| POST | `/api/v1/quality-tests/{id:int}/retire` | Active/Draft → Retired | Yes | `quality-tests:update` | 200 / 409 |
| POST | `/api/v1/quality-tests/{id:int}/new-version` | Spawn new Draft version | Yes | `quality-tests:create` | 201 |
| DELETE | `/api/v1/quality-tests/{id:int}` | Hard delete (only when Draft and unreferenced) | Yes | `quality-tests:delete` | 204 / 409 |
| **Per-Product Quality Test Requirements (CHG-FEAT-010)** | | | | | |
| POST | `/api/v1/products/{productId:int}/quality-tests` | Link an Active quality test to the product (re-activates a soft-deleted row in place) | Yes | `quality-tests:update` | 201 / 200 (re-activation) / 400, 404, 409, 503 |
| DELETE | `/api/v1/products/{productId:int}/quality-tests/{qualityTestId:int}` | Soft-delete the active requirement | Yes | `quality-tests:update` | 204 / 404 |
| GET | `/api/v1/products/{productId:int}/quality-tests` | List requirements (`?includeInactive=`, `?requiredOn=`) | Yes | `quality-tests:read` | 200 / 400 |
| POST | `/api/v1/admin/quality-test-requirements/bulk` | Admin one-time backfill — Cartesian of supplied `productIds × qualityTestIds` (idempotent; skips duplicates and non-Active tests) | Yes | `quality-tests:update` | 200 / 400 |
| **Inspection Orders** | | | | | |
| POST | `/api/v1/inspection-orders` | Create order (Draft) | Yes | `quality-inspections:create` | 201 / 400, 409 |
| GET | `/api/v1/inspection-orders` | List/search | Yes | `quality-inspections:read` | 200 |
| GET | `/api/v1/inspection-orders/{id:int}` | Get by ID | Yes | `quality-inspections:read` | 200 / 404 |
| PUT | `/api/v1/inspection-orders/{id:int}` | Update header (Draft only) | Yes | `quality-inspections:update` | 200 / 409 |
| POST | `/api/v1/inspection-orders/{id:int}/lines` | Add line | Yes | `quality-inspections:update` | 201 / 409 |
| PUT | `/api/v1/inspection-orders/{id:int}/lines/{lineId:int}` | Update line | Yes | `quality-inspections:update` | 200 / 409 |
| DELETE | `/api/v1/inspection-orders/{id:int}/lines/{lineId:int}` | Remove line | Yes | `quality-inspections:update` | 204 / 409 |
| POST | `/api/v1/inspection-orders/{id:int}/lines/{lineId:int}/executions` | Record test execution | Yes | `quality-inspections:update` | 201 / 400, 409 |
| GET | `/api/v1/inspection-orders/{id:int}/lines/{lineId:int}/executions` | List executions for a line | Yes | `quality-inspections:read` | 200 |
| POST | `/api/v1/inspection-orders/{id:int}/start` | Draft → InProgress | Yes | `quality-inspections:update` | 200 / 409 |
| POST | `/api/v1/inspection-orders/{id:int}/complete` | InProgress → Completed | Yes | `quality-inspections:update` | 200 / 409 |
| POST | `/api/v1/inspection-orders/{id:int}/close` | Completed → Closed | Yes | `quality-inspections:update` | 200 / 409 |
| POST | `/api/v1/inspection-orders/{id:int}/cancel` | * → Cancelled (Draft/InProgress only when no executions) | Yes | `quality-inspections:cancel` | 200 / 409 |
| **Quality Holds** | | | | | |
| POST | `/api/v1/quality-holds` | Place hold | Yes | `quality-holds:create` | 201 / 400, 409 |
| GET | `/api/v1/quality-holds` | List/search holds | Yes | `quality-holds:read` | 200 |
| GET | `/api/v1/quality-holds/{id:int}` | Get hold by ID | Yes | `quality-holds:read` | 200 / 404 |
| POST | `/api/v1/quality-holds/{id:int}/release` | Active → Released | Yes | `quality-holds:release` | 200 / 409 |
| GET | `/api/v1/quality-holds/active-check?warehouseId=&productId=` | Consumer-side active-hold check (CHG-FEAT-009) | Yes | `quality-holds:read` | 200 / 400 |
| **Quality Events** | | | | | |
| GET | `/api/v1/quality-events` | List/search quality events (paginated) | Yes | `quality-events:read` | 200 |
| **Health** | | | | | |
| GET | `/health` | Liveness | No | — | 200 |
| GET | `/health/ready` | Readiness (DB + RabbitMQ) | No | — | 200 / 503 |

### 7.2 Schema Sketch (`quality` schema)

- `QualityTests` — single row per `(Code, Version)`. Columns: `Id`, `Code`, `Version`, `Name`, `Description`, `MeasurementKind`, `AcceptanceCriteria` (`nvarchar(max)` JSON), `UnitOfMeasure`, `Status`, audit columns. Indexes: `UQ_QualityTests_Code_Version`, `IX_QualityTests_Status`.
- `InspectionOrders` — Columns: `Id`, `InspectionOrderNumber`, `TriggerSource`, `SourceReferenceType`, `SourceReferenceId`, `SourceEventId`, `WarehouseId`, `Status`, `Result`, audit columns. Indexes: `UQ_InspectionOrders_InspectionOrderNumber`, `UQ_InspectionOrders_SourceEventId_Filtered` (filtered: `WHERE SourceEventId IS NOT NULL`), `IX_InspectionOrders_Status_CreatedAt`, `IX_InspectionOrders_WarehouseId`.
- `InspectionLines` — Columns: `Id`, `InspectionOrderId`, `QualityTestId` (snapshotted `(Code, Version)` denormalized), `ProductId`, `BatchId`, `LocationId`, `SampledQuantity`, `Notes`, audit. Indexes: `IX_InspectionLines_InspectionOrderId`, `UQ_InspectionLines_Order_Test_Product_Batch`.
- `TestExecutions` — Append-only. Columns: `Id`, `InspectionOrderId`, `InspectionLineId`, `QualityTestId`, `MeasurementKindSnapshot`, `NumericValue`, `BooleanValue`, `VisualPassed`, `Outcome`, `Notes`, `ExecutedAtUtc`, `ExecutedByUserId`. Indexes: `IX_TestExecutions_LineId_ExecutedAt`.
- `QualityHolds` — Columns: `Id`, `ProductId`, `BatchId`, `WarehouseId`, `LocationId` (nullable), `Reason`, `InspectionOrderId` (nullable), `Notes`, `Status`, `PlacedAtUtc`, `PlacedByUserId`, `ReleasedAtUtc`, `ReleasedByUserId`, `ReleaseReason`. Indexes: `UQ_QualityHolds_ActiveTuple` (unique filtered: `(ProductId, BatchId, WarehouseId, LocationId) WHERE Status = 'Active'`), `IX_QualityHolds_Status_PlacedAt`.
- `QualityEvents` — Append-only audit log. Columns: `Id`, `EventType`, `EntityType`, `EntityId`, `UserId`, `OccurredAtUtc`, `Payload`, `InspectionOrderNumber`, `QualityTestCode`, `CorrelationId`. Indexes: `IX_QualityEvents_OccurredAt`, `IX_QualityEvents_EntityType_EntityId`, `IX_QualityEvents_InspectionOrderNumber`.
- `ProductQualityTestRequirements` (CHG-FEAT-010) — Per-product mapping of required quality tests consulted by the consumer-driven inspection-order pipeline. Columns: `Id` (INT IDENTITY PK), `ProductId` (INT NOT NULL — cross-context reference to `inventory.Products`, no physical FK), `QualityTestId` (INT NOT NULL — FK to `quality.QualityTests(Id)` with `ON DELETE NO ACTION`), `RequiredOn` (nvarchar(20) NOT NULL — one of `GoodsReceipt`, `ProductionOutput`, `Both`), `IsActive` (BIT NOT NULL DEFAULT 1 — soft-delete flag), `CreatedAtUtc`, `CreatedByUserId`, `DeactivatedAtUtc` (nullable), `DeactivatedByUserId` (nullable). Indexes: `UQ_ProductQualityTestRequirements_Product_Test_Active` (unique filtered: `(ProductId, QualityTestId) WHERE IsActive = 1` — soft-deleted rows do NOT block re-link), `IX_ProductQualityTestRequirements_ProductId`, `IX_ProductQualityTestRequirements_QualityTestId`.

All tables use INT IDENTITY PKs per project policy (`CLAUDE.md` §0.1). All timestamps are `DATETIME2(7)` with `SYSUTCDATETIME()` default.

### 7.3 DI Composition (Program.cs sketch)

The composition root MUST register:

- `QualityDbContext` against `appsettings:ConnectionStrings:QualityDb`.
- `ISequenceGenerator` (already registered globally; the `QI` and `QT` keys are added to `SequenceDefinitions`).
- `IQualityTestService`, `IInspectionOrderService`, `ITestExecutionService`, `IQualityHoldService`, `IQualityEventService` — all scoped.
- AutoMapper profile `QualityMappingProfile` in `src/Warehouse.Mapping/Profiles/Quality/`.
- FluentValidation registration via assembly scan.
- Typed HttpClient `IInventoryClient` via `AddWarehouseHttpClient` with `forwardBearerToken: true` per `SDD-INFRA-001` §2.12 and `CHG-ENH-007`.
- MassTransit with two consumers (`GoodsReceiptCompletedEventConsumer`, `ProductionOutputInspectionConsumer`) and the standard publish endpoint.
- Health checks: `AddDbContextCheck<QualityDbContext>()` and `AddRabbitMQ(...)` for readiness; liveness has no checks.
- `UseWarehousePipeline(...)` for correlation-ID middleware, ProblemDetails, JWT auth.

### 7.4 Cross-Service Calls (Inventory)

The Quality service uses the existing `IInventoryClient` typed client for cross-service validation:

- `GetWarehouseByIdAsync` — called when creating inspection orders and holds.
- `GetLocationByIdAsync` (already exists) — for line/hold location validation.
- `GetProductByIdAsync` (already exists) — to read `RequiresBatchTracking` and (new in Phase 2) `RequiresInspection` on the product.
- `GetBatchByIdAsync` (NEW — extension to `IInventoryClient`, Phase 2 reflective update to `SDD-INFRA-001` §2.12 and `CHG-ENH-007`) — to verify a batch belongs to the supplied product and is not deleted. **OQ-1: this method may be deferred if Phase 2 chooses to do `(product, batch)` validation only at hold-place time via `GetProductByIdAsync` + a lighter `BatchExistsAsync` call. The decision is left to the implementator.**

All outbound calls go through Polly resilience pipelines (retry + circuit breaker + timeout) registered in `Warehouse.Infrastructure` per `SDD-INFRA-001`. A circuit-open or `5xx` failure MUST surface as HTTP 503 `SERVICE_UNAVAILABLE` to the API caller.

### 7.5 Sequence Keys (added reflectively to SDD-INFRA-003 in Phase 2)

| Sequence Key | Format Pattern | Example Output | Reset Policy | Padding | Used By |
|---|---|---|---|---|---|
| `QI` | `QI-{yyyyMMdd}-{nnnn}` | `QI-20260523-0001` | Daily | 4 | Quality — Inspection Orders |
| `QT` | `QT-{nnnnnn}` | `QT-000001` | Never | 6 | Quality — Quality Test auto-codes (only when caller omits Code) |

### 7.6 Permissions (added reflectively to SDD-AUTH-001 in Phase 2)

| Permission | Description |
|---|---|
| `quality-tests:read` | View quality test definitions |
| `quality-tests:create` | Create new quality tests + spawn new versions |
| `quality-tests:update` | Edit Draft tests + activate / retire |
| `quality-tests:delete` | Hard-delete Draft, unreferenced tests |
| `quality-inspections:read` | View inspection orders, lines, executions |
| `quality-inspections:create` | Create manual inspection orders |
| `quality-inspections:update` | Add lines, record executions, transition Draft↔InProgress↔Completed↔Closed |
| `quality-inspections:cancel` | Cancel an inspection order (separate permission from `:update` so cancellation rights can be granted to a narrower role) |
| `quality-holds:read` | View quality holds |
| `quality-holds:create` | Place new holds |
| `quality-holds:release` | Release active holds |
| `quality-events:read` | View the quality event log |

---

## 8. Operational Notes

- **Logging:** NLog with structured templates. Every service method MUST log at `Information` level on entry with `{InspectionOrderId}`, `{QualityTestId}`, `{HoldId}` properties where applicable. Errors logged at `Error` with the bound exception. Event publishing failures logged at `Warning` (publish is fire-and-forget; the DB transaction still commits).
- **Caching:** None in v1 for transactional Quality data. Quality test definitions MAY be cached (lookup data) — but the v1 implementator SHOULD skip caching and revisit when usage justifies it.
- **Configuration keys:**
  - `ConnectionStrings:QualityDb` — required.
  - `Quality:AutoStartConsumerOrders` — bool, default `true`.
  - `Services:Inventory:BaseAddress` — required (Phase 2 wiring).
  - `RabbitMq:Host` / `RabbitMq:User` / `RabbitMq:Password` — required.
  - All under the standard `.template` placeholder pattern (`CLAUDE.md` §0.1 "Configuration File Policy").

---

## 9. Open Questions

1. **OQ-1 — Batch validation. RESOLVED (2026-05-26).** `IInventoryClient.GetBatchByIdAsync` is implemented (proxies `GET /api/v1/batches/{id}` on Inventory.API). `QualityHoldService.PlaceAsync` validates the batch exists AND its `ProductId` matches the request's `ProductId` — returns HTTP 400 `INVALID_BATCH` otherwise. `InspectionOrderService.AddLineAsync` performs the same validation when `BatchId` is supplied (batch-tracked products) — returns HTTP 400 `INVALID_BATCH` on missing batch or product mismatch.
2. **OQ-2 — `Product.RequiresInspection` flag. RESOLVED (2026-05-23).** Added to `Inventory.DBModel.Models.Product` with EF Core migration `AddRequiresInspectionToProduct`; default `false`; exposed via `ProductDetailDto.RequiresInspection`. Reflective update to `SDD-INV-001` §3.1 V10b shipped in Phase 2.
3. **OQ-3 — Acceptance-criteria storage shape. RESOLVED (2026-05-23).** v1 stores acceptance criteria as a single JSON column (`QualityTest.AcceptanceCriteriaJson`). `AcceptanceCriteriaEvaluator` parses and validates per measurement kind at activate/record time. A future CHG may introduce discriminated child entities if reporting needs index-friendly query shapes. **Consumer-driven inspection-line auto-population: RESOLVED (2026-05-26) by CHG-FEAT-010.** Per-product mapping landed as `quality.ProductQualityTestRequirements`; the consumer queries the table joined to `QualityTests` filtering by `IsActive`, `RequiredOn` scope, and `QualityTest.Status = Active`. Behavior is a tightening — no inspection order is created when zero requirements match. Operators populate the table via the three new endpoints under `/api/v1/products/{productId}/quality-tests` and the admin bulk endpoint `POST /api/v1/admin/quality-test-requirements/bulk`.
4. **OQ-4 — Hold semantics in v1. RESOLVED (2026-05-26) for the pick-list flow by CHG-FEAT-009.** `QualityHoldPlacedEvent` / `QualityHoldReleasedEvent` continue to be published to the bus. Fulfillment's `PickListService.GenerateAsync` now consults the new `GET /api/v1/quality-holds/active-check` endpoint via `IQualityClient` and refuses pick-list generation with HTTP 409 / `PRODUCT_ON_QUALITY_HOLD` when an active hold is detected for the SO's `(WarehouseId, ProductId)` pair. Other downstream consumers (Shipment release, Customer Return inbound, Inventory reservation pipeline) remain out of scope; further CHGs may extend the pattern. The `QualityHoldDto.AdvisoryOnly` flag is retained for backwards compatibility but no longer accurately reflects pick-list enforcement.
5. **OQ-5 — Idempotency on `TestExecution`. RESOLVED (2026-05-23).** NOT in v1. The immutable append-only model permits duplicates; the UI surfaces "latest". Revisit if customers report duplicate-submit bugs.

### Validation surface decisions (kind-aware criteria, V21/V36)

- **V5 / V6 / V7 (kind-aware acceptance-criteria shape).** Kind-aware validation lives in the service layer (`AcceptanceCriteriaEvaluator`), invoked from `QualityTestService.CreateAsync` and `ActivateAsync`. Malformed criteria return HTTP 400 (or 409 on activate) with code `INVALID_ACCEPTANCE_CRITERIA`. FluentValidation on `CreateQualityTestRequest` does NOT duplicate this — moving it into the validator would require shape-matching the discriminated JSON structure inside a validator chain. A future CHG may move the rules into FluentValidation for symmetry with `CHG-ENH-005`.
- **V21 (InspectionLine location-warehouse membership) and V36 (QualityHold location-warehouse membership). RESOLVED (2026-05-23).** Both services now call `IInventoryClient.GetLocationByIdAsync` when a `LocationId` is supplied and reject with `INVALID_LOCATION` (HTTP 400) if the storage location does not exist or belongs to a different warehouse than the order (V21) or the hold target (V36). `IInventoryClient.GetLocationByIdAsync` is a new typed-client method calling `GET /api/v1/storage-locations/{id}` on Inventory.API.

---

## 10. Frontend Scope Sketch (informational — `SDD-UI-007-quality-spa` will own the actual UI spec)

The frontend module that consumes this service will follow the existing precedent (`SDD-UI-004` Purchasing, `SDD-UI-005` Fulfillment):

- **Routes:** `/quality/tests`, `/quality/tests/:id`, `/quality/tests/create`, `/quality/tests/:id/edit`; `/quality/inspections`, `/quality/inspections/:id`, `/quality/inspections/create`, `/quality/inspections/:id/edit`; `/quality/holds`, `/quality/holds/:id`, `/quality/holds/create`; `/quality/events`.
- **Modal-vs-page (per `SDD-UI-002`):** Every CRUD form organism MUST accept a `mode: 'dialog' | 'page'` prop; listings MUST be mode-aware via `layout.isPageMode`.
- **Density (per `SDD-UI-001`):** Every Vuetify component MUST bind `:density="vm.layout.vuetifyDensity"`.
- **Back navigation (per `useGoBack`):** Detail-page back buttons MUST call `useGoBack().goBack({ name: '<listing>' })`.
- **i18n:** Every `errors.QUAL_*` code from §4 MUST exist in BOTH `frontend/src/shared/i18n/locales/en.ts` and `bg.ts` BEFORE the backend ships (or in the same PR).
- **Correlation IDs:** The shared Axios client already attaches `X-Correlation-ID`; no module-specific work required.
- **API error mapping:** All `catch` blocks MUST go through `notification.error(getApiErrorMessage(err, t))`.

The frontend implementation is OUT of scope for this SDD; it will be tracked under `SDD-UI-007-quality-spa` once the backend Phase 2/3/4/5 pipeline completes.
