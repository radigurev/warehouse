# CHG-ENH-008 — Consumer-Side Correlation Propagation and Negative On-Hand Warning

| Field | Value |
|---|---|
| **Change ID** | CHG-ENH-008 |
| **Title** | Consumer-Side Correlation Propagation and Negative On-Hand Warning |
| **Status** | Active |
| **Priority** | P2 (operational hygiene; closes two intentional v1 deferrals) |
| **Source of Truth** | Authoritative for new behavior; reflective for `SDD-INFRA-001` §2.1–2.2 and `CHG-FEAT-008` §2.6/§4 |
| **Type** | Enhancement |
| **Author** | spec-writer |
| **Date** | 2026-05-23 |
| **Parent / Related Specs** | `CHG-FEAT-008` (Open Questions Q3 + Q4), `SDD-INFRA-001` §2.1–2.2, `CHG-ENH-006`, `SDD-OBS-001`, `SDD-INV-002` §2.5 |

---

## 1. Context & Scope

### 1.1 Why this change

`CHG-FEAT-008` (Inventory Consumers for Production Events — Active) shipped with two intentional v1 deferrals that its Phase 4 validation flagged as actionable follow-ups:

- **Q3 — Consumer-side correlation ID propagation.** `Warehouse.Infrastructure.Correlation.CorrelationIdAccessor` (`src/Warehouse.Infrastructure/Correlation/CorrelationIdAccessor.cs`) reads `CorrelationId` exclusively from `HttpContext.Items` — it returns `null` inside any MassTransit consumer scope because no HTTP context exists there. Consequently, when a consumer (e.g. `MaterialConsumedEventConsumer`) calls `IStockMovementService.RecordAsync`, the service publishes its downstream events (`StockMovementRecordedEvent`, `InventoryEventOccurredEvent`) via `IPublishEndpoint.PublishWithCorrelationAsync(event, _correlationIdAccessor, ct)` (see `CorrelatedPublishExtensions.cs`) — and the accessor returns `null`. The events therefore reach RabbitMQ with `CorrelationId = null`, breaking the end-to-end correlation chain claimed in `SDD-INFRA-001` §2.1–2.2 and softened in `CHG-FEAT-008` §2.6 B6. Logging scopes inside the consumer remain correlated because each consumer explicitly calls `_logger.BeginScope({ CorrelationId = evt.CorrelationId, … })`, but the published event payload field is null.

- **Q4 — Negative on-hand warning.** `CHG-FEAT-008` §2.6 B22 and §4 E6 stipulate that when a `MaterialConsumedEvent` drives `StockLevel.QuantityOnHand` negative, the consumer MUST emit a structured `Warning` log entry. V1 left this as a `[Ignore]`d unit-test placeholder; the warning is not currently emitted.

### 1.2 Scope (covered)

1. New scoped service `IMutableCorrelationIdAccessor` + `MutableCorrelationIdAccessor` in `Warehouse.Infrastructure/Correlation/` that exposes a settable `CorrelationId` string.
2. New open-generic MassTransit consume filter `InboundCorrelationFilter<T> : IFilter<ConsumeContext<T>>` in `Warehouse.Infrastructure/Correlation/` that, on every inbound message implementing `ICorrelatedEvent`, copies `context.Message.CorrelationId` onto the scoped `IMutableCorrelationIdAccessor` resolved from the consume scope's `IServiceProvider` (obtained via `context.TryGetPayload<IServiceProvider>(out var sp)` — the MassTransit 8.x convention).
3. Update of `CorrelationIdAccessor.CorrelationId` to prefer the value held by `IMutableCorrelationIdAccessor` when non-null, falling back to the existing `HttpContext.Items` lookup. (`CorrelationIdAccessor` becomes a composite — same injection point, same `ICorrelationIdAccessor` interface, no call-site changes anywhere.)
4. DI wiring in `Warehouse.Infrastructure.Extensions.ServiceCollectionExtensions`:
   - Register `IMutableCorrelationIdAccessor` as `Scoped` alongside the existing `ICorrelationIdAccessor` registration.
   - Wire the filter via `cfg.UseConsumeFilter(typeof(InboundCorrelationFilter<>), context)` inside `AddWarehouseMessageBus` (the central method used by all microservices).
5. Update of `MaterialConsumedEventConsumer.Consume` to perform a post-record `StockLevel` lookup (after `IStockMovementService.RecordAsync` returns `Result.Success`) keyed by the same tuple used by `StockMovementService.UpdateStockLevelAsync` (`ProductId`, `WarehouseId`, `LocationId`, `BatchId`); when the resulting row's `QuantityOnHand < 0`, emit a structured `Warning` log entry matching the `CHG-FEAT-008` §4 E6 template.
6. Reflective spec updates (deferred to Phase 2 of this change):
   - `SDD-INFRA-001` §2.1–2.2: document the composite accessor + `InboundCorrelationFilter<T>` pattern.
   - `CHG-FEAT-008` §2.6 B6 (correlation claim), B22 (negative on-hand warning), §4 E6, Open Questions Q3 + Q4: mark as resolved with forward reference to `CHG-ENH-008`.
   - `SDD-INV-002` §2.5: update the "Inbound from Production events" subsection to note the warning behavior and the propagation of correlation IDs onto downstream events.

### 1.3 Scope (excluded — explicit out-of-scope)

- **Persisting the correlation ID into the `StockMovement` entity itself.** Movements remain correlation-free at rest; the correlation ID only surfaces on the published `StockMovementRecordedEvent` / `InventoryEventOccurredEvent`. Persisting it would require a schema change and is a separate observability concern.
- **Alerting (Grafana/Prometheus rule) on the negative-on-hand warning.** This change emits the structured log entry only; alert rule authoring belongs in `SDD-OBS-001`.
- **Reversing or auto-correcting the underlying consumption that drove on-hand negative.** Per `CHG-FEAT-008` B22 the consumer still completes successfully and acks the message; the warning is informational.
- **Other consumer pipelines.** Functionally this change targets `MaterialConsumedEventConsumer` for the negative-on-hand check. **However**, because the new `InboundCorrelationFilter<T>` is registered inside the central `AddWarehouseMessageBus` extension, every consumer in every service using that extension (Auth, Customers, EventLog, Fulfillment, Inventory, Production, Purchasing) automatically inherits inbound correlation propagation as a positive side-effect. This is documented in §2 and is **not** treated as a separate change.

### 1.4 Cross-References

- `SDD-INFRA-001` — Logging, Health, Resilience & Configuration (§2.1–2.2 correlation surface)
- `SDD-OBS-001` — Observability (correlation requirements)
- `SDD-INV-002` — Stock Levels & Stock Movements (§2.5 Inbound from Production events)
- `SDD-EVTLOG-001` — EventLog domain events
- `CHG-ENH-006` — Correlation ID Propagation Across MassTransit (sibling)
- `CHG-FEAT-008` — Inventory Consumers for Production Events (parent)

---

## 2. Behavior

### 2.1 Happy Path — Inbound correlation propagation (filter)

Given an `IConsumer<MaterialConsumedEvent>` registered through `AddWarehouseMessageBus`, when a message arrives carrying `CorrelationId = "abc-123"`:

- **B1 (MUST)** The MassTransit pipeline MUST invoke `InboundCorrelationFilter<MaterialConsumedEvent>.Send(context, next)` before `IConsumer<MaterialConsumedEvent>.Consume(context)` is called.
- **B2 (MUST)** Inside `Send`, the filter MUST resolve the scoped `IMutableCorrelationIdAccessor` from the consume scope's `IServiceProvider`, obtained via `context.TryGetPayload<IServiceProvider>(out var sp)` (the MassTransit 8.x payload convention for accessing the per-message DI scope). The filter MAY wrap the resolution in a defensive `try`/`catch` and log a Warning rather than letting an `InvalidOperationException` from a missing registration tear down the consume pipeline (see §4 E1 for the corresponding error rule).
- **B3 (MUST)** When `context.Message.CorrelationId` is non-null and non-whitespace, the filter MUST assign it to `IMutableCorrelationIdAccessor.CorrelationId` before calling `next.Send(context)`.
- **B4 (MUST)** When the consumer body subsequently calls any code path that depends on `ICorrelationIdAccessor` (e.g. `IStockMovementService.RecordAsync` → `IPublishEndpoint.PublishWithCorrelationAsync`), the resolved `CorrelationIdAccessor` MUST return `"abc-123"`.
- **B5 (MUST)** As a result, every downstream event published from inside the consume scope (`StockMovementRecordedEvent`, `InventoryEventOccurredEvent`, `ProductionEventOccurredEvent`, …) MUST carry `CorrelationId = "abc-123"`.

### 2.2 Happy Path — Negative on-hand warning (`MaterialConsumedEventConsumer`)

Given a `MaterialConsumedEvent` whose `Quantity` exceeds the current `StockLevel.QuantityOnHand` for the matching `(ProductId, WarehouseId, LocationId, BatchId)` tuple:

- **B6 (MUST)** The consumer MUST first call `IStockMovementService.RecordAsync` exactly as today and require a `Result.Success` return before performing any post-record inspection.
- **B7 (MUST)** After success, the consumer MUST query the `StockLevel` row using the same tuple (`ProductId`, `WarehouseId`, `LocationId`, `BatchId`) and the same predicate semantics used by `StockMovementService.UpdateStockLevelAsync` (lines 196–207 — `LocationId` null-equality and `BatchId` null-equality are compared with `==`, including the null-vs-null branch).
- **B8 (MUST)** When the resulting row's `QuantityOnHand < 0`, the consumer MUST emit exactly one `ILogger.LogWarning` entry whose structured message template matches `CHG-FEAT-008` §4 E6:
  ```
  Negative on-hand detected after MaterialConsumedEvent {EventId}: 
    Product={ProductId}, Warehouse={WarehouseId}, Location={LocationId}, 
    Batch={BatchId}, QuantityOnHand={QuantityOnHand}, 
    ProductionOrderNumber={ProductionOrderNumber}, CorrelationId={CorrelationId}
  ```
  All fields MUST be passed as structured properties (no string interpolation in the log call).
- **B9 (MUST)** When the resulting row's `QuantityOnHand >= 0` (including exactly zero), the consumer MUST NOT emit the warning.
- **B10 (MUST)** The post-record lookup MUST NOT be added to `ProductionOutputEventConsumer` — outputs only increase stock and cannot drive on-hand negative through this path.

### 2.3 Edge Cases

- **B11 (MUST)** **Event without `CorrelationId`.** When `context.Message.CorrelationId` is `null`, empty string, or whitespace, the filter MUST NOT overwrite `IMutableCorrelationIdAccessor.CorrelationId`. (The accessor's existing value — typically `null` because the scope is fresh — is preserved; the composite `CorrelationIdAccessor` then continues to fall back to HTTP context, which is also null in a consumer scope, so downstream events carry `null` — matching today's behavior.)
- **B12 (MUST)** **Filter throws.** If the filter's `Send` body throws for any reason (e.g. DI resolution failure), the exception MUST propagate to MassTransit's retry pipeline rather than be swallowed — but the filter MUST be defensively coded so that the `IMutableCorrelationIdAccessor` resolution is its only failure surface, and only intentional faults (`InvalidOperationException` from a missing DI registration) bubble. The filter MUST NOT wrap `next.Send(context)` in `try/catch` of its own — exceptions from the downstream consumer flow through unchanged.
- **B13 (MUST)** **Consumption that lands exactly at zero.** When `RecordAsync` succeeds and the resulting `StockLevel.QuantityOnHand == 0`, the consumer MUST NOT emit the warning (`< 0` only).
- **B14 (MUST)** **`StockLevel` row missing after `RecordAsync` success.** This is an invariant violation (the service always upserts), but to remain robust the consumer MUST treat a missing row as `not-negative` and skip the warning. It MUST log an `ILogger.LogError` entry (one only) describing the integrity gap and continue normally — it MUST NOT throw and MUST NOT cause MassTransit to retry the message (the actual movement was already recorded).
- **B15 (MUST)** **Post-record query throws.** If the `StockLevel` lookup throws (`DbException`, `OperationCanceledException` except as B16 below, etc.), the consumer MUST log an `ILogger.LogError` with the exception and complete normally without rethrowing. The principle: the warning is informational and MUST NOT cause the message to be redelivered when the movement has already been persisted.
- **B16 (MUST)** **Cancellation.** When `cancellationToken.IsCancellationRequested` is true at the point of the post-record query, the consumer MUST observe the cancellation by propagating `OperationCanceledException` from the `await` site (the standard EF Core behavior) — this is the one exception to B15 because cancellation is an orchestrator signal, not an integrity failure.
- **B17 (MUST)** **Composite accessor inside an HTTP request.** When a controller action runs (HTTP context is present), the new `IMutableCorrelationIdAccessor` is also constructed (it is scoped), but its `CorrelationId` is `null` because no filter set it. `CorrelationIdAccessor.CorrelationId` MUST then fall through to the existing `HttpContext.Items[CorrelationIdMiddleware.ItemKey]` lookup, returning the value middleware put there. Existing HTTP behavior MUST be preserved exactly.
- **B18 (MUST)** **Composite accessor inside a consumer.** Inside a consume scope (no HTTP context), `IMutableCorrelationIdAccessor.CorrelationId` is set by the filter (B3) and `HttpContextAccessor.HttpContext` is `null`. `CorrelationIdAccessor.CorrelationId` MUST return the mutable value.
- **B19 (MUST)** **Non-correlated message types.** The filter is registered open-generic — MassTransit instantiates one closed `InboundCorrelationFilter<T>` per `T` consumed. The filter's `Send` MUST perform a runtime check (`context.Message is ICorrelatedEvent correlated`) and no-op when the message does not implement the marker. (Constraining `T` to `ICorrelatedEvent` at the type level is not possible because MassTransit's `UseConsumeFilter` open-generic registration requires the filter to accept any `T`. The runtime check keeps the filter universally applicable.)
- **B20 (MUST)** **Concurrent consumptions racing the warning query.** Two concurrent `MaterialConsumedEvent` consumers may both drive a shared `(ProductId, WarehouseId, LocationId, BatchId)` row negative. Both consumers MAY emit warnings (one per consume), or only the later-committing one may see the negative value — both outcomes are acceptable; the spec MUST NOT require deduplication of warnings across concurrent consumes.

### 2.4 Side Effects — All consumers across all services

- **B21 (MUST be acknowledged in the spec)** Because `InboundCorrelationFilter<T>` is registered inside `AddWarehouseMessageBus` and every microservice in the solution uses that extension to configure MassTransit, the filter automatically applies to every consumer registered in every service: Auth (`UserActionLog…` if any), Customers, EventLog (`*EventOccurredEvent` consumers), Fulfillment, Inventory (`GoodsReceiptCompleted…`, `MaterialConsumed…`, `ProductionOutput…`), Production, Purchasing. The behavioral consequence — downstream events published from inside any of those consumer scopes now carry the correct inbound `CorrelationId` — is a positive side effect of this change and MUST be noted in the reflective `SDD-INFRA-001` §2.1–2.2 update.

---

## 3. Validation Rules

This change does not introduce DTOs or input contracts; there are no field-level validation rules.

- **V1 (MUST)** `IMutableCorrelationIdAccessor.CorrelationId` MUST accept any non-null, non-empty string and `null`. It MUST NOT trim or normalize whitespace — the filter (B11) is the single point that decides whether to assign.

---

## 4. Error Rules

| # | Trigger | Type | Mapping |
|---|---|---|---|
| **E1** | `IMutableCorrelationIdAccessor` not registered, or `IServiceProvider` payload absent (developer error) | DI resolution failure inside the filter | The filter's defensive `try`/`catch` around resolution swallows the exception and emits a `Warning` log entry. The consumer pipeline continues with the inbound correlation ID *not* propagated to downstream events (degrades gracefully to the legacy null-on-publish behavior); the symptom is detectable via the warning log and the absence of `CorrelationId` on downstream-event payloads. Rationale: the protected block is the filter's own resolution — NOT `next.Send` — so this does not contravene §2.3 B12. |
| **E2** | Filter's downstream (`next.Send(context)`) throws | Consumer exception | Unchanged — the filter MUST NOT catch. MassTransit applies its existing retry/error queue policy. |
| **E3** | `StockLevel` row missing after `RecordAsync` success (B14) | Data integrity gap | `ILogger.LogError` with the consumed event ID, the tuple keys, and a description "StockLevel row missing after successful RecordAsync — skipping negative on-hand check". Consumer completes normally (acks). No exception thrown. |
| **E4** | Post-record `StockLevel` query throws non-cancellation exception (B15) | Transient DB/EF failure | `ILogger.LogError` with the exception. Consumer completes normally (acks the original movement). No exception thrown. |
| **E5** | Post-record query cancelled (B16) | Cooperative cancellation | `OperationCanceledException` propagates per EF Core conventions; MassTransit treats as standard cancellation. |
| **E6** | `QuantityOnHand < 0` detected (B8) | Negative on-hand warning | `ILogger.LogWarning` with the structured template specified in B8. Not an exception; the consumer continues and acks. Matches `CHG-FEAT-008` §4 E6. |

No new error code constants are introduced. No new ProblemDetails responses (this change is event-bus / logging only, not HTTP).

---

## 5. Versioning Notes

- **v1 — Initial specification.**
- This change is **non-breaking** at the API surface: no DTO changes, no controller changes, no event-contract changes. `ICorrelationIdAccessor` keeps its existing single property; `MutableCorrelationIdAccessor` is a new sibling type. All public-facing behavior either improves (correlation now propagates correctly through consumers) or is additive (warning log line).
- One additive runtime behavior is observable: downstream events published from inside a MassTransit consume scope now carry a non-null `CorrelationId` (the inbound message's value). Consumers of those events that previously coped with `null` will continue to work; consumers that rely on the value being present will start working.
- The post-record `StockLevel` query adds exactly one indexed point read per `MaterialConsumedEvent` consumption. Acceptable overhead given the index on `(ProductId, WarehouseId, LocationId, BatchId)` already maintained by `StockMovementService.UpdateStockLevelAsync`.

---

## 6. Test Plan

All tests live in `Warehouse.Inventory.API.Tests` unless noted. Each test MUST carry `[Category("CHG-ENH-008")]` and a `// Arrange — spec §<ref>` comment per project precedent.

### 6.1 Unit — Filter

- `[Unit] InboundCorrelationFilter_MessageWithCorrelationId_SetsMutableAccessor` — Verifies B3. Build a `Mock<ConsumeContext<MaterialConsumedEvent>>` with `Message.CorrelationId = "abc-123"`; verify `IMutableCorrelationIdAccessor.CorrelationId` is `"abc-123"` after `Send`. Lives in `Warehouse.Infrastructure.Tests` (new project — or in `Warehouse.Inventory.API.Tests/Unit/Correlation/` if no infrastructure test project exists; spec-writer's preference: ship inside `Warehouse.Inventory.API.Tests` to keep the test landscape unchanged).
- `[Unit] InboundCorrelationFilter_MessageWithoutCorrelationId_DoesNotOverwriteAccessor` — Verifies B11. Pre-seed `IMutableCorrelationIdAccessor.CorrelationId = "preset"`, send a message with `CorrelationId = null`; assert the accessor still reads `"preset"`. Repeat for empty string and whitespace.
- `[Unit] InboundCorrelationFilter_NonCorrelatedMessage_NoOp` — Verifies B19. Closes the filter over a dummy `T` that does NOT implement `ICorrelatedEvent` (e.g. `class FakeMessage { }`); assert `IMutableCorrelationIdAccessor.CorrelationId` is unchanged.
- `[Unit] InboundCorrelationFilter_DownstreamThrows_ExceptionPropagates` — Verifies E2 / B12. Configure `next.Send` to throw `InvalidOperationException`; assert the exception escapes `Send` unchanged.

### 6.2 Unit — Composite accessor

- `[Unit] CorrelationIdAccessor_PrefersMutableOverHttpContext` — Verifies B18. Configure `IMutableCorrelationIdAccessor.CorrelationId = "mut-1"` and `IHttpContextAccessor.HttpContext.Items[CorrelationIdMiddleware.ItemKey] = "http-1"`; assert the accessor returns `"mut-1"`.
- `[Unit] CorrelationIdAccessor_FallsBackToHttpContextWhenMutableIsNull` — Verifies B17. `IMutableCorrelationIdAccessor.CorrelationId = null`, HTTP context has `"http-1"`; assert the accessor returns `"http-1"`.
- `[Unit] CorrelationIdAccessor_ReturnsNullWhenBothSourcesEmpty` — Sanity. Both sources null; accessor returns `null`. Confirms the existing fallback semantics still hold.

### 6.3 Unit — `MaterialConsumedEventConsumer` negative on-hand

- `[Unit] MaterialConsumedEventConsumer_OnHandRemainsPositive_DoesNotEmitWarning` — Verifies B9. Mock `IStockMovementService.RecordAsync` → `Result.Success`; seed an in-memory `InventoryDbContext` (or stub the new reader) so the post-record `StockLevel` query returns `QuantityOnHand = 10`; verify the mocked `ILogger` was NOT called with `LogLevel.Warning`.
- `[Unit] MaterialConsumedEventConsumer_OnHandAtZero_DoesNotEmitWarning` — Verifies B13. Same setup, `QuantityOnHand = 0`; verify no warning.
- `[Unit] MaterialConsumedEventConsumer_OnHandGoesNegative_EmitsWarningWithE6Template` — Verifies B8. `QuantityOnHand = -3`; verify `ILogger.LogWarning` was invoked exactly once with all structured properties from the E6 template (`EventId`, `ProductId`, `WarehouseId`, `LocationId`, `BatchId`, `QuantityOnHand`, `ProductionOrderNumber`, `CorrelationId`).
- `[Unit] MaterialConsumedEventConsumer_StockLevelRowMissing_LogsErrorAndCompletes` — Verifies B14 / E3. Make the post-record query return `null`; verify one `ILogger.LogError` is emitted, no exception thrown, no warning emitted.
- `[Unit] MaterialConsumedEventConsumer_StockLevelQueryThrows_LogsErrorAndCompletes` — Verifies B15 / E4. Make the post-record query throw `DbUpdateException`; verify one `ILogger.LogError` is emitted, no exception escapes the consumer.
- `[Unit] MaterialConsumedEventConsumer_BatchTrackedProduct_LooksUpRowByBatchId` — Verifies B7 tuple semantics for batch-tracked products. Seed two `StockLevel` rows for the same `(ProductId, WarehouseId, LocationId)` with different `BatchId`s; verify only the row matching the event's `BatchId` is inspected for the warning.
- `[Unit] MaterialConsumedEventConsumer_NullLocation_LooksUpRowByNullLocation` — Verifies B7 null-equality semantics for `LocationId`.

### 6.4 Unit — `ProductionOutputEventConsumer` does not check on-hand

- `[Unit] ProductionOutputEventConsumer_DoesNotPerformPostRecordStockLevelQuery` — Verifies B10. Spy on the `InventoryDbContext` (or the injected reader); after `RecordAsync` success, assert no `StockLevel` lookup occurs and no warning is ever logged regardless of the stock level state.

### 6.5 Integration — Cross-service correlation flow

- `[Integration] ProductionConsumption_PropagatesCorrelationIdToDownstreamEvents` — Verifies B1–B5 end-to-end. Use MassTransit's `InMemoryTestHarness` with the real `Warehouse.Inventory.API` consumer wiring (`AddWarehouseMessageBus` registers the filter); publish a `MaterialConsumedEvent` with `CorrelationId = "test-corr-xyz"`; assert the harness captures a published `StockMovementRecordedEvent` whose `CorrelationId == "test-corr-xyz"` and a `InventoryEventOccurredEvent` with the same value.
- `[Integration] ProductionOutput_PropagatesCorrelationIdToDownstreamEvents` — Same but for `ProductionOutputEvent`.
- `[Integration] EventWithNullCorrelationId_DownstreamEventsAlsoNull` — Verifies B11. Publish a `MaterialConsumedEvent` with `CorrelationId = null`; assert downstream events also have `null` (no fabricated value introduced).

### 6.6 Integration — Negative on-hand warning end-to-end

- `[Integration] ProductionConsumption_DrivesOnHandNegative_LogsWarning` — Verifies B6–B8. Seed `StockLevel.QuantityOnHand = 5` for a product/warehouse/location/null-batch combination; publish a `MaterialConsumedEvent` with `Quantity = 10`; using a captured `ITestLoggerProvider` (or `NSubstitute`-wrapped `ILogger<MaterialConsumedEventConsumer>`), assert exactly one `Warning` entry matching the E6 template and that `StockLevel.QuantityOnHand` is now `-5`.
- `[Integration] ProductionConsumption_ExactlyConsumesAllOnHand_NoWarning` — Verifies B13. Seed `QuantityOnHand = 10`, publish `Quantity = 10`; assert no warning logged, `QuantityOnHand = 0` afterwards.

### 6.7 Coverage matrix

| MUST | Test(s) |
|---|---|
| B1, B2, B3 | `InboundCorrelationFilter_MessageWithCorrelationId_SetsMutableAccessor`, `ProductionConsumption_PropagatesCorrelationIdToDownstreamEvents` |
| B4, B5 | `ProductionConsumption_PropagatesCorrelationIdToDownstreamEvents`, `ProductionOutput_PropagatesCorrelationIdToDownstreamEvents` |
| B6 | All `MaterialConsumedEventConsumer_OnHand*` tests |
| B7 | `MaterialConsumedEventConsumer_BatchTrackedProduct_LooksUpRowByBatchId`, `MaterialConsumedEventConsumer_NullLocation_LooksUpRowByNullLocation` |
| B8 | `MaterialConsumedEventConsumer_OnHandGoesNegative_EmitsWarningWithE6Template`, `ProductionConsumption_DrivesOnHandNegative_LogsWarning` |
| B9, B13 | `MaterialConsumedEventConsumer_OnHandRemainsPositive_DoesNotEmitWarning`, `MaterialConsumedEventConsumer_OnHandAtZero_DoesNotEmitWarning`, `ProductionConsumption_ExactlyConsumesAllOnHand_NoWarning` |
| B10 | `ProductionOutputEventConsumer_DoesNotPerformPostRecordStockLevelQuery` |
| B11 | `InboundCorrelationFilter_MessageWithoutCorrelationId_DoesNotOverwriteAccessor`, `EventWithNullCorrelationId_DownstreamEventsAlsoNull` |
| B12 / E2 | `InboundCorrelationFilter_DownstreamThrows_ExceptionPropagates` |
| B14 / E3 | `MaterialConsumedEventConsumer_StockLevelRowMissing_LogsErrorAndCompletes` |
| B15 / E4 | `MaterialConsumedEventConsumer_StockLevelQueryThrows_LogsErrorAndCompletes` |
| B17 | `CorrelationIdAccessor_FallsBackToHttpContextWhenMutableIsNull` |
| B18 | `CorrelationIdAccessor_PrefersMutableOverHttpContext` |
| B19 | `InboundCorrelationFilter_NonCorrelatedMessage_NoOp` |
| B20 | Acknowledged as acceptable — no test required (spec explicitly does not mandate dedup) |
| B21 | Reflective documentation update only — no test required |

---

## 7. Implementation Notes (non-normative — guidance for Phase 2)

These notes are advisory; the spec authoritative requirements are in §2.

- **Composite accessor.** `CorrelationIdAccessor` becomes a constructor-injecting both `IHttpContextAccessor` and `IMutableCorrelationIdAccessor`. The property getter checks mutable first (non-null wins), then HTTP. Keep `CorrelationIdAccessor` `sealed`. No interface change.
- **Mutable accessor.** A minimal `sealed class MutableCorrelationIdAccessor : IMutableCorrelationIdAccessor { public string? CorrelationId { get; set; } }` is sufficient. No thread-safety annotations needed — each consume opens its own DI scope, and within a single consume the work is awaited sequentially.
- **Filter probe.** MassTransit requires `IFilter<T>` implementations to implement `Probe(ProbeContext context)`. Use `context.CreateFilterScope("inbound-correlation")` per MassTransit convention; this is observability only and is not a behavioral requirement of this spec.
- **Reader abstraction.** B7's post-record lookup can either inject `InventoryDbContext` directly into `MaterialConsumedEventConsumer` or go through a narrow new `IStockLevelReader` interface. The spec does not mandate either path — Phase 2 implementator may choose based on test-friendliness and project conventions. **Recommendation:** inject `InventoryDbContext` directly (matches the existing consumer/service idiom in this codebase; one indexed point read is cheap; no extra abstraction layer).
- **Filter ordering.** `cfg.UseConsumeFilter(typeof(InboundCorrelationFilter<>), context)` SHOULD be the FIRST filter wired inside `AddWarehouseMessageBus`'s `ConfigureEndpoints` callback, so the mutable accessor is populated before any other filter or the consumer body executes.
- **No call-site changes outside `Warehouse.Infrastructure`.** No service, controller, consumer, or test outside `Warehouse.Infrastructure/Correlation/` and `Warehouse.Infrastructure.Extensions.ServiceCollectionExtensions` needs to change to gain inbound correlation propagation. The `MaterialConsumedEventConsumer` change is for B6–B8 (warning) only, independent of the correlation work.

---

## 8. Open Questions

None. Q3 (correlation propagation mechanism) and Q4 (negative on-hand warning) inherited from `CHG-FEAT-008` are resolved by this spec.

---

## 9. Phase 2 Reflective Spec Updates Required

These updates MUST be performed by the Phase 2 implementator alongside the code change:

| Spec | Section | Update |
|---|---|---|
| `SDD-INFRA-001` | §2.1–2.2 | Document the composite `CorrelationIdAccessor` + scoped `IMutableCorrelationIdAccessor` + open-generic `InboundCorrelationFilter<T>` pattern. Note that the filter is wired centrally in `AddWarehouseMessageBus` and applies to all consumers in all services. |
| `CHG-FEAT-008` | §2.6 B6 | Mark resolved — correlation IDs now propagate to downstream events. Forward reference to CHG-ENH-008. |
| `CHG-FEAT-008` | §2.6 B22 | Mark resolved — negative on-hand warning is now emitted by `MaterialConsumedEventConsumer`. Forward reference to CHG-ENH-008. |
| `CHG-FEAT-008` | §4 E6 | Mark as implemented (no template change); forward reference to CHG-ENH-008. |
| `CHG-FEAT-008` | Open Questions Q3, Q4 | Mark resolved — both close out under CHG-ENH-008. |
| `SDD-INV-002` | §2.5 (Inbound from Production events) | Note that downstream `StockMovementRecordedEvent` and `InventoryEventOccurredEvent` published from these consumers now carry the inbound `CorrelationId`. Note that `MaterialConsumedEventConsumer` emits a structured `Warning` post-record when `QuantityOnHand < 0`. |
| `docs/cross-reference-map.md` | New CHG-ENH-008 section | Add per existing precedent — list `IMutableCorrelationIdAccessor`, `MutableCorrelationIdAccessor`, `InboundCorrelationFilter<T>`, updated `CorrelationIdAccessor`, `ServiceCollectionExtensions.AddWarehouseMessageBus`, updated `MaterialConsumedEventConsumer`, and the reflective spec touchpoints above. |
