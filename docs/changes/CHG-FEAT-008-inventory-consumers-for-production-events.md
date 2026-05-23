# CHG-FEAT-008 — Inventory Consumers for Production Events

> Status: Active
> Last updated: 2026-05-23
> Owner: TBD
> Priority: P1
> Version: v1

## 1. Context & Scope

**ISA-95 Conformance:** This change executes ISA-95 Part 2 §7 (Material Model — Material Movement) by completing the consumer side of two Material Movement events: Production Consumption and Production Output. It operationalizes ISA-95 Part 3 §6.5 (Production Execution Management → Material Movement) by ensuring that the Operations Event published by the Production Execution function (Production.API) is consumed by Inventory Operations (Inventory.API) and persisted as an immutable Stock Event (`StockMovement` row with reason codes `ProductionConsumption` / `ProductionOutput` per the reason-code extensions in `.claude/context/isa95.md`). It satisfies Rule 10 (Immutable Operations Events) by keeping `StockMovement` append-only and by introducing an idempotency key (`SourceEventId`) that preserves 1:1 traceability between the source Operations Event and the recorded Stock Event.

**Why this change is needed:**

`Warehouse.Production.API` publishes two domain events that represent material movement on the shop floor:

- `MaterialConsumedEvent` — raw material has been issued to a production order (outbound from stock).
- `ProductionOutputEvent` — a finished or semi-finished good has been produced (inbound to stock).

Both event records are defined in `src/Warehouse.ServiceModel/Events/` as `sealed record : ICorrelatedEvent` with `required` fields (`ProductionOrderId`, `ProductionOrderNumber`, `MaterialConsumptionId` / `ProductionOutputId`, `ProductId`, `WarehouseId`, `LocationId?`, `Quantity` (positive), `BatchId?`, `*ByUserId`, `*AtUtc`, `CorrelationId`).

**`Warehouse.Inventory.API` has zero `IConsumer<>` implementations for either event** (verified during Phase 5 ISA-95 validation of `SDD-PROD-001`). As a result:

- No `StockMovement` row is written when production consumes raw material or produces finished goods.
- `StockLevel.QuantityOnHand` never moves on production activity.
- Inventory ceases to be the system of record for material movement triggered by production — directly violating `SDD-PROD-001` §2.4.1 and §2.5.1.

This change spec introduces two MassTransit consumers in `Warehouse.Inventory.API` that close the end-to-end material-movement loop by reusing the existing `IStockMovementService.RecordAsync` pipeline. No new business rules are introduced; the source-of-truth behavior already lives in `SDD-PROD-001` (production publishes events) and `SDD-INV-002` (inventory records movements). This change documents and schedules the integration mechanics — wiring up the two consumers, defining the idempotency strategy, and adding a small schema column to support deduplication on redelivery.

**Scope:**

- [x] Backend API changes (`Warehouse.Inventory.API/Consumers/`, `Program.cs` MassTransit wiring)
- [x] Database schema changes (new `StockMovement.SourceEventId` column + unique-where-not-null index)
- [ ] Frontend changes
- [x] Configuration changes (none required — MassTransit/RabbitMQ wiring already exists; this change only adds two `AddConsumer<>()` registrations)

**Out of scope (deferred to future CHGs):**

- **Outbox pattern for guaranteed delivery.** Tracked as known deviation #4 in `CLAUDE.md`. Producer side (Production.API) remains fire-and-forget for now; the consumer-side idempotency introduced here intentionally makes the system tolerant of MassTransit's default redelivery semantics.
- **Wiring `StockMovementReferenceType.ProductionOrder` into the `StockMovement` entity / request.** The enum value already exists in `Warehouse.Common.Enums.StockMovementReferenceType` but no `ReferenceType`/`ReferenceId` field exists on the entity or `RecordStockMovementRequest`. For v1 this change piggybacks on the existing `ReferenceNumber` string (carrying `ProductionOrderNumber`, e.g. `"MO-20260523-0001"`). A follow-up CHG can add a typed reference column. Tracked as a follow-up.
- **Quality holds, batch auto-creation for production output.** For v1 the consumer trusts that the upstream Production.API has already enforced batch-required validation per product (it does). If `BatchId` is provided on the event, it is propagated; if not provided for a batch-tracked product the consumer fails the movement and lets MassTransit retry (Production.API would not have published the event in the first place, so this is a defensive path).
- **Compensation / reversal of consumed stock when a production order is cancelled.** Not required — `SDD-PROD-001` already blocks cancellation after consumption via `Cancel_AfterConsumption_Returns409`.
- **Forward edits to `SDD-PROD-001` §2.4.1 / §2.5.1 to cross-reference this CHG.** These reflective spec updates happen during Phase 2 (implementator phase) of this change, not as part of writing this spec.
- **Quantity-on-hand underflow blocking.** `IStockMovementService.RecordAsync` does not currently block negative `QuantityOnHand`. This change does NOT introduce a block — it logs a structured warning when consumption would drive on-hand negative but allows the movement to succeed (production shop-floor reality may temporarily outrun the inventory feed). A future spec may tighten this.

**Related specs:**

- `SDD-PROD-001` §2.4.1 — "Inventory MUST decrement on `MaterialConsumedEvent`." Reflective — this change makes the rule executable.
- `SDD-PROD-001` §2.5.1 — "Inventory MUST increment on `ProductionOutputEvent`." Reflective — this change makes the rule executable.
- `SDD-INV-002` — Stock Management. Authoritative addition — a new sub-section "Inbound from Production events" MUST be added during Phase 2 documenting the two consumers, idempotency strategy, and reason-code mapping. This sub-section is described in §7.5 below.
- `SDD-EVTLOG-001` — Domain event conventions. Reused unchanged.
- `SDD-INFRA-001` §2.3 — Correlation ID propagation. The events already carry `CorrelationId`; the consumer MUST open an ambient correlation scope from `event.CorrelationId` before invoking the service so downstream logs and the published `StockMovementRecordedEvent` carry the same ID.
- `CHG-ENH-006` — Correlation ID propagation gaps. This change consumes the contract established there.
- `CHG-ENH-005` — Error code / localization contract. Followed for any new error code constants introduced here.

---

## 2. Behavior (RFC 2119)

### 2.1 Consumer Registration

- **B1.** `Warehouse.Inventory.API` MUST register two new MassTransit consumers via `services.AddMassTransit(...)` in `Program.cs`:
  - `AddConsumer<MaterialConsumedEventConsumer>()`
  - `AddConsumer<ProductionOutputEventConsumer>()`
- **B2.** Both consumers MUST be `sealed class` implementations of `IConsumer<MaterialConsumedEvent>` / `IConsumer<ProductionOutputEvent>` respectively, located in `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/`.
- **B3.** Both consumers MUST take constructor dependencies on `IStockMovementService` and `ILogger<TConsumer>` only. They MUST NOT take `IMongoCollection<T>`, raw `DbContext`, or repository instances — the existing service handles persistence, event publishing, and stock-level recompute.
- **B4.** Both consumers MUST follow the file/naming precedent established by `src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/GoodsReceiptCompletedConsumer.cs` and `GoodsReceiptLineAcceptedConsumer.cs`.

### 2.2 Correlation Scope

- **B5.** On entry, each consumer MUST open a logging scope (`ILogger.BeginScope`) populated with `CorrelationId` from `context.Message.CorrelationId`. All structured log statements emitted from the consumer body (including from `IStockMovementService` calls) MUST inherit that scope so the entire chain shares one correlation ID.
- **B6. Resolved by CHG-ENH-008 (2026-05).** The published downstream events (`StockMovementRecordedEvent` and `InventoryEventOccurredEvent`, both raised by `RecordAsync`) carry the same `CorrelationId` as the inbound event. The `InboundCorrelationFilter<T>` registered inside `AddWarehouseMessageBus` populates the scoped `IMutableCorrelationIdAccessor` before the consumer body runs; the composite `CorrelationIdAccessor` then returns the inbound value to `PublishWithCorrelationAsync`. See `SDD-INFRA-001` §2.2.1 and `CHG-ENH-008`.

### 2.3 MaterialConsumedEvent Consumer Behavior

- **B7.** On receipt of a valid `MaterialConsumedEvent`, `MaterialConsumedEventConsumer` MUST construct a `RecordStockMovementRequest` with:
  - `ProductId = event.ProductId`
  - `WarehouseId = event.WarehouseId`
  - `LocationId = event.LocationId`
  - `Quantity = -event.Quantity` (sign-flipped — event carries positive consumption magnitude, stock movement is outbound)
  - `ReasonCode = StockMovementReason.ProductionConsumption`
  - `BatchId = event.BatchId`
  - `ReferenceNumber = event.ProductionOrderNumber`
  - `SourceEventId = $"MaterialConsumption:{event.MaterialConsumptionId}"` (prefixed form prevents ID-space collisions with other event sources writing to the same unique index; see §2.5 and §7.3)
  - `Notes = null`
- **B8.** The consumer MUST call `IStockMovementService.RecordAsync(request, userId: event.ConsumedByUserId, cancellationToken: context.CancellationToken)`.
- **B9.** On `Result.IsSuccess == true`, the consumer MUST log an `Information` event including `ProductionOrderNumber`, `ProductId`, `Quantity` (signed), `StockMovementId`, and complete normally so MassTransit acknowledges the message.

### 2.4 ProductionOutputEvent Consumer Behavior

- **B10.** On receipt of a valid `ProductionOutputEvent`, `ProductionOutputEventConsumer` MUST construct a `RecordStockMovementRequest` with:
  - `ProductId = event.ProductId`
  - `WarehouseId = event.WarehouseId`
  - `LocationId = event.LocationId`
  - `Quantity = +event.Quantity` (sign preserved — production output is inbound)
  - `ReasonCode = StockMovementReason.ProductionOutput`
  - `BatchId = event.BatchId`
  - `ReferenceNumber = event.ProductionOrderNumber`
  - `SourceEventId = $"ProductionOutput:{event.ProductionOutputId}"` (prefixed form — see B7 rationale)
  - `Notes = null`
- **B11.** The consumer MUST call `IStockMovementService.RecordAsync(request, userId: event.ProducedByUserId, cancellationToken: context.CancellationToken)`.
- **B12.** On `Result.IsSuccess == true`, the consumer MUST log an `Information` event including `ProductionOrderNumber`, `ProductId`, `Quantity`, `StockMovementId`, and `BatchId` (when present), and complete normally.

### 2.5 Idempotency on Redelivery

- **B13.** A new optional column `SourceEventId` (nullable `nvarchar(100)`) MUST be added to the `StockMovement` entity to record the originating event's stable identifier (`MaterialConsumptionId` or `ProductionOutputId`). This column MUST be indexed with a **unique filtered index** that applies only when `SourceEventId IS NOT NULL`. The index name MUST be `IX_StockMovement_SourceEventId_Unique` and MUST be created via an EF Core migration.
- **B14.** `RecordStockMovementRequest` MUST be extended with an optional `SourceEventId : string?` (max length 100). The existing `RecordStockMovementRequestValidator` MUST add `RuleFor(x => x.SourceEventId).MaximumLength(100)`; no required-rule is introduced (back-compat for all existing callers that omit it). Whitespace-only `SourceEventId` MUST be normalized to `null` by `StockMovementService` (treated as "not idempotency-tracked") so accidental empty strings do not poison the unique index.
- **B15.** `StockMovementService.RecordAsync` MUST, when `request.SourceEventId` is non-null and non-empty, perform a pre-check: query `StockMovement.WHERE SourceEventId = @id` and, on hit, return `Result<StockMovementDto>.Success(existingDto)` without persisting a new row or publishing a new event. This makes the consumer idempotent under MassTransit redelivery and any subsequent at-least-once delivery semantics introduced later (e.g., outbox).
- **B16.** Because the column is unique-filtered, a concurrent race between two redeliveries of the same event MUST be caught by `DbUpdateException` on `SaveChangesAsync`. The service MUST catch `DbUpdateException` whose inner SQL error references the new index, re-query by `SourceEventId`, and return the existing `StockMovementDto` as success.
- **B17.** Movements written by paths that have no source event (manual adjustments, the existing goods-receipt consumers, etc.) MUST leave `SourceEventId` null and are unaffected by the new unique-filtered index.

### 2.6 Error Handling and Retry

- **B18.** If `IStockMovementService.RecordAsync` returns a `Result.Failure(...)`, the consumer MUST log a structured `Error` (with `ProductionOrderNumber`, `ProductId`, error code, error message) and **throw a new `InvalidOperationException`** so MassTransit applies the configured RabbitMQ redelivery policy.
- **B19.** This behavior deviates from `GoodsReceiptCompletedConsumer.cs`, which wraps the entire body in a broad try/catch and swallows failures. The deviation is intentional and justified: production-event-driven stock movements are the system of record for shop-floor activity; silently swallowing a failure would cause inventory drift with no operator-visible signal. The goods-receipt path is being reviewed under a separate concern; this change does NOT modify it.
- **B20.** Transient infrastructure failures (DB connection lost, etc.) MUST surface as exceptions and let MassTransit retry. Idempotency (B13–B16) guarantees a successful retry does not double-write.
- **B21.** Each consumer MUST apply two-tier validation:
  1. **Structural pre-check (acknowledge without retry)** — `ProductionOrderId`, `MaterialConsumptionId`/`ProductionOutputId`, `ProductId`, `WarehouseId`, `Quantity`, and `*ByUserId` MUST all be `> 0`. If any fails, the consumer MUST log a structured `Error` enumerating the offending fields and complete normally (acknowledge the message without throwing). Rationale: retrying a structurally broken event yields the same failure forever and only delays DLQ — silently acking and emitting an error log is the operational equivalent.
  2. **Semantic validation (throw to retry)** — if `IStockMovementService.RecordAsync` returns `Result.Failure` (e.g., `INVALID_PRODUCT`, `INVALID_WAREHOUSE`, `BATCH_REQUIRED` once those rules are wired), the consumer MUST throw per B18 so MassTransit retries. Persistent failures end up on the dead-letter queue per the existing MassTransit configuration.
- **B22. Resolved by CHG-ENH-008 (2026-05).** A consumption that would drive `StockLevel.QuantityOnHand` negative MUST NOT be blocked — the movement is still persisted and the level allowed to go negative (production shop-floor reality may temporarily outrun the inventory feed). After `RecordAsync` returns success, `MaterialConsumedEventConsumer` performs an `AsNoTracking` lookup against `InventoryDbContext.StockLevels` on the `(ProductId, WarehouseId, LocationId, BatchId)` tuple and emits a structured `LogLevel.Warning` matching the §4 E6 template when `QuantityOnHand < 0`. A missing row (integrity gap) and a query failure are both logged at `LogLevel.Error` and swallowed — the consumer still acks because the movement is already persisted. See `CHG-ENH-008` §2.2 B6-B10.

### 2.7 Edge Cases

- **B23.** *Duplicate redelivery* — Two deliveries of the same `MaterialConsumedEvent` (same `MaterialConsumptionId`) MUST result in exactly one `StockMovement` row, one `StockLevel.QuantityOnHand` decrement, and one published `StockMovementRecordedEvent`. The second delivery MUST be acknowledged as success without side effects (B15). The same applies to `ProductionOutputEvent` (same `ProductionOutputId`).
- **B24.** *Batch-tracked product* — When the event carries a non-null `BatchId`, the consumer MUST propagate it to `RecordStockMovementRequest.BatchId`. The service already persists `BatchId` on the `StockMovement` row and updates the batch-aware stock level. The consumer MUST NOT attempt to create or look up the batch — Production.API is responsible for batch existence (`SDD-PROD-001`).
- **B25.** *Event with `LocationId = null`* — Permitted. The service records the movement at warehouse level and updates the warehouse-level stock level. No location-level row is touched.
- **B26.** *Concurrent consumption + output for the same product, warehouse, location* — Each event has a distinct `SourceEventId`, so both are recorded independently. The `StockLevel.QuantityOnHand` update is serialized by the existing service-layer concurrency strategy (`SDD-INV-002`).

---

## 3. Validation Rules

| # | Field / Input | Rule | Error Code | HTTP-equivalent |
|---|---|---|---|---|
| V1 | Inbound event payload | `ProductId`, `WarehouseId`, `Quantity`, `ProductionOrderId`, `ProductionOrderNumber`, `MaterialConsumptionId`/`ProductionOutputId`, `*ByUserId`, `*AtUtc`, `CorrelationId` MUST all be non-default (enforced by `required` modifier on the event records — deserialization fails fast otherwise) | n/a (record contract) | n/a (MassTransit deserialization error → DLQ) |
| V2 | `event.Quantity` | MUST be `> 0` on the wire (events carry positive magnitudes) — enforced upstream by Production.API. The consumer MUST sign-flip for consumption (B7) but MUST NOT itself reject `Quantity == 0` — it is a malformed-event case handled by V5 below | `INVALID_QUANTITY` (from `InventoryErrorCodes`) | 400-equivalent → retry → DLQ |
| V3 | `RecordStockMovementRequest.Quantity` | MUST be `!= 0` (existing rule in `RecordStockMovementRequestValidator`). After sign-flip, `-event.Quantity` is non-zero iff `event.Quantity` is non-zero | `INVALID_QUANTITY` | 400-equivalent |
| V4 | `RecordStockMovementRequest.SourceEventId` | When non-null, length MUST be `<= 100` (new rule introduced by this change). When null, the request behaves identically to existing callers (back-compat) | `INVALID_SOURCE_EVENT_ID` (NEW) | 400-equivalent |
| V5 | `RecordStockMovementRequest.ProductId` | MUST resolve to an existing product (existing rule). On miss, the consumer logs error and lets MassTransit retry | `INVALID_PRODUCT` | 400-equivalent |
| V6 | `RecordStockMovementRequest.WarehouseId` | MUST resolve to an existing warehouse (existing rule) | `INVALID_WAREHOUSE` | 400-equivalent |
| V7 | `RecordStockMovementRequest.BatchId` (when product `RequiresBatchTracking == true`) | MUST be non-null — but this is enforced upstream by Production.API, so the consumer trusts the event and lets the existing service-layer validation surface any drift as a `Result.Failure` that triggers retry | `BATCH_REQUIRED` | 400-equivalent |

**Cross-field rule:** When `SourceEventId` is non-null and a `StockMovement` row with the same `SourceEventId` already exists, the service MUST short-circuit to `Result.Success(existingDto)` (B15) — this is treated as success, not as a validation failure.

---

## 4. Error Rules

| # | Condition | Log Level | Retry Behavior | Error Code (constant) | Message (developer English) |
|---|---|---|---|---|---|
| E1 | Inbound event fails MassTransit deserialization (missing `required` field) | `Error` (logged by MassTransit) | DLQ after retry exhaustion | n/a — wire-format error | n/a |
| E2 | `RecordStockMovementRequestValidator` rejects request (e.g., `Quantity == 0`, `SourceEventId` too long) | `Error` | MassTransit retry → DLQ | The validator's `WithErrorCode(...)` | "Stock-movement request failed validation: {code} — {detail}" |
| E3 | Duplicate redelivery — `SourceEventId` already persisted | `Information` | Acknowledged without retry (B15) | n/a — treated as success | "Duplicate {EventType} ignored: SourceEventId={id} already recorded as StockMovementId={id}" |
| E4 | `IStockMovementService.RecordAsync` returns `Result.Failure` for any reason (invalid product, invalid warehouse, batch-required, etc.) | `Error` | Throw → MassTransit retry → DLQ | The failure's `ErrorCode` | "Stock movement failed for {EventType}: code={code}, detail={detail}, ProductionOrderNumber={pon}, ProductId={pid}" |
| E5 | `DbUpdateException` from unique-filtered-index race on `SourceEventId` | `Information` | Caught by service, re-query and return success (B16) | n/a — treated as success | "Concurrent redelivery detected: refreshed existing StockMovementId={id}" |
| E6 | Consumption would drive `QuantityOnHand` negative | `Warning` (implemented by CHG-ENH-008) | None — movement is still persisted (B22) | n/a — not an error | "Negative on-hand detected after MaterialConsumedEvent {EventId}: Product={ProductId}, Warehouse={WarehouseId}, Location={LocationId}, Batch={BatchId}, QuantityOnHand={QuantityOnHand}, ProductionOrderNumber={ProductionOrderNumber}, CorrelationId={CorrelationId}" |
| E7 | Any other unhandled exception (transient DB failure, RabbitMQ blip mid-handler, etc.) | `Error` | Throw → MassTransit retry → DLQ | n/a (raw exception) | "Unhandled exception in {ConsumerName}: {ExceptionType}" |
| E8 | Concurrent insert race on the `SourceEventId` unique index lost AND the post-race re-query found no winning row | `Error` | Caught by service, returned as `Result.Failure` → throws per B18 → MassTransit retry → DLQ | `InventoryErrorCodes.StockMovementRaceLost` (`STOCK_MOVEMENT_RACE_LOST`) | "Concurrent SourceEventId={id} race lost but no winning row was found on re-query." |

**ProblemDetails mapping:** None — consumers do not return HTTP responses. The error codes above flow into structured logs and (in failure cases) into the dead-letter queue payload.

---

## 5. Versioning Notes

- **v1** — Initial change specification.

**API version impact:** No version bump. No HTTP endpoint contracts change. The `RecordStockMovementRequest` DTO gains an optional `SourceEventId` field; existing callers that omit it are unaffected.

**Database migration required:** Yes — single migration adding `StockMovement.SourceEventId` (nullable `nvarchar(100)`) and the unique-filtered index `IX_StockMovement_SourceEventId_Unique`. Backwards-compatible: existing rows are left with `NULL`.

**Backwards compatibility:** Fully compatible.

- DTO field is optional and nullable.
- Validator rule is `MaximumLength(100)`-only (no required-check).
- Service short-circuit on duplicate `SourceEventId` is a strict addition — it only fires when the new field is set.
- The unique-filtered index applies only `WHERE SourceEventId IS NOT NULL`, so legacy `NULL`-source movements coexist.

**Behavioural broadening:** After deployment, every `MaterialConsumedEvent` and `ProductionOutputEvent` published by Production.API will cause a `StockMovement` to be written and a `StockLevel.QuantityOnHand` update. Production has been publishing these events since the production module went live, so a one-time backlog catch-up is possible if any events sit on the queue. This is expected — operators can reconcile via the standard movements UI.

---

## 6. Test Plan

### Unit Tests

- [ ] `[Unit] MaterialConsumedEventConsumer_ValidEvent_RecordsNegativeStockMovement` — fake `IStockMovementService` captures the `RecordStockMovementRequest`; assert `Quantity == -event.Quantity`, `ReasonCode == ProductionConsumption`, `ReferenceNumber == event.ProductionOrderNumber`, `SourceEventId == $"MaterialConsumption:{event.MaterialConsumptionId}"`, `userId == event.ConsumedByUserId`.
- [ ] `[Unit] MaterialConsumedEventConsumer_PropagatesLocationIdAndBatchId` — event carries `LocationId` and `BatchId`; assert both are passed through to the request.
- [ ] `[Unit] MaterialConsumedEventConsumer_NullLocationId_PassesThroughAsNull` — event with `LocationId == null` produces a request with `LocationId == null`; no exception.
- [ ] `[Unit] MaterialConsumedEventConsumer_DuplicateEvent_DoesNotDoubleConsume` — fake service returns `Result.Success(existingDto)` (simulating `SourceEventId` short-circuit); assert consumer logs Information and completes; assert no exception is thrown and the second invocation does not call any second method on the service.
- [ ] `[Unit] MaterialConsumedEventConsumer_ServiceReturnsFailure_ThrowsToTriggerRetry` — fake service returns `Result.Failure("INVALID_PRODUCT", ..., 400)`; assert consumer throws `InvalidOperationException`, logs Error, and does NOT swallow.
- [ ] `[Unit] MaterialConsumedEventConsumer_InheritsCorrelationIdFromEvent` — capture the ambient correlation ID seen by the service mock during the call; assert it equals `event.CorrelationId`.
- [ ] `[Unit] ProductionOutputEventConsumer_ValidEvent_RecordsPositiveStockMovement` — assert `Quantity == +event.Quantity`, `ReasonCode == ProductionOutput`, `ReferenceNumber == event.ProductionOrderNumber`, `SourceEventId == $"ProductionOutput:{event.ProductionOutputId}"`, `userId == event.ProducedByUserId`.
- [ ] `[Unit] ProductionOutputEventConsumer_BatchTrackedProduct_PersistsBatchId` — event carries `BatchId`; assert it is on the request passed to the service.
- [ ] `[Unit] ProductionOutputEventConsumer_DuplicateEvent_DoesNotDoubleProduce` — same idempotency pattern as the consumption-side test.
- [ ] `[Unit] ProductionOutputEventConsumer_ServiceReturnsFailure_ThrowsToTriggerRetry` — same retry pattern.
- [ ] `[Unit] StockMovementService_RecordAsync_WithDuplicateSourceEventId_ReturnsExistingMovement` — seed a `StockMovement` with `SourceEventId = "abc"`; call `RecordAsync` with the same `SourceEventId`; assert no new row is inserted, no event is published, and the returned DTO matches the seeded row.
- [ ] `[Unit] StockMovementService_RecordAsync_WithNullSourceEventId_AlwaysInsertsNewRow` — back-compat — two calls with `SourceEventId = null` produce two distinct rows.
- [ ] `[Unit] StockMovementService_RecordAsync_DbUpdateExceptionOnSourceEventIndex_ReQueriesAndReturnsSuccess` — simulate a `DbUpdateException` whose inner exception's message contains `IX_StockMovement_SourceEventId_Unique`; assert the service catches it, re-queries by `SourceEventId`, and returns `Success`.
- [ ] `[Unit] RecordStockMovementRequestValidator_SourceEventId_TooLong_FailsWithCode` — `SourceEventId` of 101 chars produces `INVALID_SOURCE_EVENT_ID`.
- [ ] `[Unit] RecordStockMovementRequestValidator_SourceEventId_Null_Passes` — back-compat.
- [ ] `[Unit] MaterialConsumedEventConsumer_ConsumptionDrivesOnHandNegative_LogsWarningButSucceeds` — seed `StockLevel.QuantityOnHand = 5`; event consumes 10; assert movement is persisted, `QuantityOnHand` ends at `-5`, and a structured Warning log entry was emitted with on-hand before/after values.

### Integration Tests

- [ ] `[Integration] ProductionConsumption_EndToEnd_DecrementsInventoryStock` — using MassTransit's `InMemoryTestHarness` against the Inventory.API DI graph: publish a `MaterialConsumedEvent` for a seeded product/warehouse with `QuantityOnHand = 100`, `Quantity = 10`; assert that exactly one `StockMovement` row is written with `Quantity = -10`, `ReasonCode = ProductionConsumption`, `ReferenceNumber = event.ProductionOrderNumber`, `SourceEventId = $"MaterialConsumption:{event.MaterialConsumptionId}"`; assert `StockLevel.QuantityOnHand == 90`; assert one `StockMovementRecordedEvent` was published.
- [ ] `[Integration] ProductionOutput_EndToEnd_IncrementsInventoryStock` — same pattern for `ProductionOutputEvent` with `Quantity = 25`; assert `QuantityOnHand` rises by 25, `Quantity = +25` on the movement row.
- [ ] `[Integration] ProductionConsumption_DuplicateDelivery_IsIdempotent` — publish the same `MaterialConsumedEvent` twice; assert exactly one `StockMovement` row, `QuantityOnHand` decremented exactly once, and `StockMovementRecordedEvent` published exactly once.
- [ ] `[Integration] ProductionConsumption_ConcurrentDeliveries_HandledByUniqueIndex` — publish the same event twice concurrently via two parallel `Publish` calls in the harness; assert exactly one row persists and the harness consumer thread that lost the race returns success (via the `DbUpdateException` catch).
- [ ] `[Integration] ProductionConsumption_BatchTrackedProduct_PersistsBatchOnStockLevel` — seed a batch-tracked product and a `Batch` row; publish a `MaterialConsumedEvent` with `BatchId`; assert the batch-keyed `StockLevel` row is decremented (not the warehouse-level one).

### Database Migration Tests

- [ ] `[Integration] StockMovement_SourceEventId_Migration_AddsNullableColumnAndUniqueFilteredIndex` — apply the migration against a fresh test database; assert the column exists, is nullable, has `nvarchar(100)`, and that the unique filtered index `IX_StockMovement_SourceEventId_Unique` exists with the `WHERE SourceEventId IS NOT NULL` filter.

---

## 7. Detailed Design

### 7.1 Consumer Sketches

```csharp
// src/Interfaces/Inventory/Warehouse.Inventory.API/Consumers/MaterialConsumedEventConsumer.cs
namespace Warehouse.Inventory.API.Consumers;

public sealed class MaterialConsumedEventConsumer : IConsumer<MaterialConsumedEvent>
{
    private readonly IStockMovementService _stockMovements;
    private readonly ILogger<MaterialConsumedEventConsumer> _logger;

    public MaterialConsumedEventConsumer(
        IStockMovementService stockMovements,
        ILogger<MaterialConsumedEventConsumer> logger)
    {
        _stockMovements = stockMovements;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<MaterialConsumedEvent> context)
    {
        MaterialConsumedEvent evt = context.Message;
        using IDisposable? scope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = evt.CorrelationId,
            ["ProductionOrderNumber"] = evt.ProductionOrderNumber,
            ["ProductId"] = evt.ProductId
        });

        RecordStockMovementRequest request = new()
        {
            ProductId = evt.ProductId,
            WarehouseId = evt.WarehouseId,
            LocationId = evt.LocationId,
            Quantity = -evt.Quantity,
            ReasonCode = StockMovementReason.ProductionConsumption,
            BatchId = evt.BatchId,
            ReferenceNumber = evt.ProductionOrderNumber,
            SourceEventId = $"MaterialConsumption:{evt.MaterialConsumptionId}",
            Notes = null
        };

        Result<StockMovementDto> result = await _stockMovements
            .RecordAsync(request, userId: evt.ConsumedByUserId, context.CancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            _logger.LogError(
                "Stock movement failed for MaterialConsumedEvent: code={ErrorCode}, detail={ErrorMessage}",
                result.ErrorCode, result.ErrorMessage);
            throw new InvalidOperationException(
                $"MaterialConsumedEvent consumer failed: {result.ErrorCode} — {result.ErrorMessage}");
        }

        _logger.LogInformation(
            "Production consumption recorded: StockMovementId={StockMovementId}, Quantity={Quantity}",
            result.Value!.Id, request.Quantity);
    }
}
```

`ProductionOutputEventConsumer` is structurally identical, swapping `MaterialConsumedEvent` for `ProductionOutputEvent`, sign-flip removed, `ReasonCode = ProductionOutput`, `SourceEventId = $"ProductionOutput:{evt.ProductionOutputId}"`, `userId = evt.ProducedByUserId`.

### 7.2 MassTransit Wiring

In `src/Interfaces/Inventory/Warehouse.Inventory.API/Program.cs`, the existing `AddMassTransit(...)` block already registers two consumers. The change adds two more:

```csharp
busConfigurator.AddConsumer<MaterialConsumedEventConsumer>();
busConfigurator.AddConsumer<ProductionOutputEventConsumer>();
```

No queue-naming changes are required — MassTransit's endpoint convention assigns one queue per consumer by default.

### 7.3 Schema Change

**Entity:** `src/Databases/Warehouse.Inventory.DBModel/Models/StockMovement.cs`

```csharp
public string? SourceEventId { get; set; }
```

**EF Core configuration:** `src/Databases/Warehouse.Inventory.DBModel/Configurations/StockMovementConfiguration.cs`

```csharp
builder.Property(x => x.SourceEventId)
    .HasMaxLength(100)
    .IsRequired(false);

builder.HasIndex(x => x.SourceEventId)
    .IsUnique()
    .HasFilter("[SourceEventId] IS NOT NULL")
    .HasDatabaseName("IX_StockMovement_SourceEventId_Unique");
```

**Migration:** A new EF Core migration named `AddStockMovementSourceEventId` MUST be created. SQL preview:

```sql
ALTER TABLE [inv].[StockMovement] ADD [SourceEventId] NVARCHAR(100) NULL;

CREATE UNIQUE INDEX [IX_StockMovement_SourceEventId_Unique]
    ON [inv].[StockMovement] ([SourceEventId])
    WHERE [SourceEventId] IS NOT NULL;
```

Schema and table names MUST match the existing `StockMovement` table; the implementator MUST verify the actual schema prefix before generating the migration.

### 7.4 Request DTO and Validator Changes

**DTO:** `RecordStockMovementRequest` gains:

```csharp
public string? SourceEventId { get; set; }
```

**Validator:** `RecordStockMovementRequestValidator` gains one rule:

```csharp
RuleFor(x => x.SourceEventId)
    .MaximumLength(100)
    .WithErrorCode(InventoryErrorCodes.InvalidSourceEventId);
```

**New error code constant:** `src/Warehouse.Common/ErrorCodes/InventoryErrorCodes.cs`

```csharp
public const string InvalidSourceEventId = "INVALID_SOURCE_EVENT_ID";
```

Frontend i18n: per `CHG-ENH-005`, a matching `errors.INVALID_SOURCE_EVENT_ID` entry MUST be added to `frontend/src/shared/i18n/locales/{en,bg}.ts` in the same PR — though this code is only reachable via an internal misuse of the API (consumers always pass a short GUID-string), so the user-facing copy can be generic ("Internal error while recording the movement. Please retry.").

### 7.5 Service Layer Changes

`StockMovementService.RecordAsync` gains a short prologue:

```csharp
if (!string.IsNullOrWhiteSpace(request.SourceEventId))
{
    StockMovement? existing = await _db.StockMovements
        .AsNoTracking()
        .FirstOrDefaultAsync(x => x.SourceEventId == request.SourceEventId, ct)
        .ConfigureAwait(false);

    if (existing is not null)
    {
        _logger.LogInformation(
            "Duplicate stock-movement event ignored: SourceEventId={SourceEventId}, StockMovementId={StockMovementId}",
            request.SourceEventId, existing.Id);
        return Result<StockMovementDto>.Success(_mapper.Map<StockMovementDto>(existing));
    }
}
```

The existing `SaveChangesAsync` call MUST be wrapped in a try/catch for `DbUpdateException` that inspects the inner SQL error for the new unique-index name and, on match, re-queries by `SourceEventId` and returns the existing row.

### 7.6 Reflective SDD Updates (Phase 2 work, not part of this spec)

The implementator phase MUST update `SDD-INV-002` to add a new sub-section under the consumer/listener part of the spec:

> **§2.x — Inbound from Production events.** Inventory listens for `MaterialConsumedEvent` and `ProductionOutputEvent` published by Production.API. Each event MUST result in exactly one `StockMovement` row via `IStockMovementService.RecordAsync` using `ReasonCode = ProductionConsumption | ProductionOutput`, `ReferenceNumber = ProductionOrderNumber`, and `SourceEventId` populated with the event's stable source identifier for idempotency. See CHG-FEAT-008.

Forward references from `SDD-PROD-001` §2.4.1 and §2.5.1 ("see CHG-FEAT-008 for the inventory-side consumer mechanics") MUST be added.

### 7.7 Affected System Specs

| Spec ID | Status after this change | Notes |
|---|---|---|
| `SDD-PROD-001` §2.4.1 | Reflective | "Inventory MUST decrement on `MaterialConsumedEvent`" becomes executable. Forward reference to CHG-FEAT-008 added. |
| `SDD-PROD-001` §2.5.1 | Reflective | "Inventory MUST increment on `ProductionOutputEvent`" becomes executable. Forward reference to CHG-FEAT-008 added. |
| `SDD-INV-002` | Authoritative addition | New §2.x "Inbound from Production events" documenting the two consumers, idempotency, reason-code mapping, and the `SourceEventId` column. |
| `SDD-INFRA-001` §2.3 | Reflective | Correlation ID flows from event → consumer scope → downstream `StockMovementRecordedEvent`. No spec edit required. |
| `SDD-EVTLOG-001` | Reflective | The new `StockMovementRecordedEvent` instances published from production-event consumers carry production-order metadata via `ReferenceNumber`. No event-log spec edit required. |

---

## Migration Plan

1. **Pre-deployment:** Verify all currently-published `MaterialConsumedEvent` / `ProductionOutputEvent` messages on the bus carry the required fields. Drain or DLQ any malformed legacy events on the existing queues before consumer deployment. Pre-stage the new `InvalidSourceEventId` constant.
2. **Deployment:** Apply the EF Core migration adding `SourceEventId` + unique-filtered index. Deploy `Warehouse.Inventory.API` with both new consumers wired. Inventory will immediately begin draining any backlog of production events sitting on the new queues.
3. **Post-deployment:** Monitor the rate of `StockMovementRecordedEvent` originating from `ReasonCode = ProductionConsumption | ProductionOutput` for 48h. Watch for elevated DLQ counts on the two new MassTransit endpoints — these indicate either malformed events from Production.API or unresolvable validation failures. Watch for elevated Warning logs from B22 (negative on-hand) — first surfacing of these warnings is expected if the system has been running without inventory reconciliation.
4. **Rollback:** Revert the Inventory.API image. The two consumers vanish; events accumulate on their queues but are not destructive. The schema column is left in place (nullable, harmless). No data loss.

---

## Open Questions

- [ ] **Q1.** Should the consumer attempt a more user-friendly mapping for the `INVALID_SOURCE_EVENT_ID` code on the frontend, or accept a generic "internal error" copy? The code is reachable only via internal misuse, so a generic copy is recommended — but the implementator should confirm with UX that no operator-facing surface ever shows it before finalizing the i18n strings.
- [ ] **Q2.** Should the `DbUpdateException` re-query in `StockMovementService.RecordAsync` (B16) be guarded by checking the inner exception's `Number == 2601` / `2627` (SQL Server unique-constraint violation codes) in addition to the index-name match? Recommended yes — the implementator should add the constraint-code check defensively to avoid swallowing unrelated `DbUpdateException`s. Decision deferred to implementator's local judgment. **Phase 2 outcome:** matched on index name only; constraint-code check skipped pending observed flakiness.
- [x] **Q3. Resolved by CHG-ENH-008.** Downstream-event correlation-ID propagation. CHG-ENH-008 introduces the scoped `IMutableCorrelationIdAccessor`, makes `CorrelationIdAccessor` a composite reader (mutable first, HTTP context fallback), and registers an open-generic `InboundCorrelationFilter<T>` consume filter inside `AddWarehouseMessageBus`. From 2026-05 onward downstream events published from inside any consumer scope carry the inbound `CorrelationId`.
- [x] **Q4. Resolved by CHG-ENH-008.** Negative on-hand warning emission. `MaterialConsumedEventConsumer` now performs a post-record `StockLevel` lookup after `RecordAsync` succeeds and emits a structured `LogLevel.Warning` matching the E6 template when `QuantityOnHand < 0`. Failures of the lookup itself are logged at `LogLevel.Error` and swallowed (the movement is already persisted).
