# CHG-FEAT-009 — Quality Hold Enforcement in Fulfillment Pick-List Generation

> Status: Active
> Last updated: 2026-05-26
> Owner: TBD
> Priority: P2
> Version: v1

## 1. Context & Scope

**ISA-95 conformance:** This change materially implements the *Material Status Management* activity from ISA-95 Part 2 §7 (Material Model — Material Status) and Part 3 §6.7 (Quality Test Execution Management — outbound material-status enforcement). Until now Quality.API has emitted material-status state (`QualityHoldPlacedEvent` / `QualityHoldReleasedEvent`) but no downstream Operations function honoured it; that contradicts Rule 6 of the ISA-95 reference (Material Status MUST be respected by Material Movement). This CHG closes the loop by making Fulfillment's outbound pick-list generation refuse to release material that is currently on quality hold.

**Why this change is needed (v1 deferral history):**

`CHG-FEAT-008` introduced Quality.API with `QualityHold` as a publish-only contract; `SDD-QUAL-001` §2.4.4 explicitly carries forward this v1 deferral:

> *"The Quality service v1 ONLY publishes the hold events; it does not read or update Inventory's stock-level / available-quantity tables. Inventory and Fulfillment v1 do not consume `QualityHoldPlacedEvent` yet. Therefore, in v1, a placed hold IS visible via the `quality-holds` endpoints but does NOT physically block picking, shipping, or stock movements."*

`SDD-QUAL-001` Open Question OQ-4 names that deferral as a known limitation. This CHG resolves OQ-4 by introducing consumer-side enforcement on the most damaging outbound flow: pick-list generation. After deployment, generating a pick list for a sales order whose lines reference any product currently on an active quality hold (in the SO's warehouse) MUST be refused with a deterministic, machine-readable error.

**Architectural decision — pull, not push:**

This CHG locks the **pull pattern** via a new typed HttpClient `IQualityClient`, mirroring the `IInventoryClient` / `ICustomerClient` pattern established by `CHG-ENH-007`. The push alternative (consume `QualityHoldPlacedEvent` / `QualityHoldReleasedEvent` in Fulfillment and maintain a `Fulfillment.QualityHolds` read-model table) was rejected because:

- Pick-list generation is a low-frequency, request-time check. Latency budget is sub-50ms for a single Polly-wrapped HTTP round trip.
- A push-based read model would double the number of moving parts (an extra DB table, two consumers, an eventual-consistency window) and introduce stale-read risk during the window between hold-placement and consumer catch-up — exactly the worst kind of stale read because "no hold yet visible" would allow held material to ship.
- v1 enforcement covers only outbound pick-list generation, a single call site. The complexity ratio of a push pipeline vs a pull HTTP call is unjustified.

If a future CHG needs hold-aware enforcement on a hot path (per-pick revalidation, real-time UI badges, large-fan-out shipment release), the push pattern becomes a candidate and can be added without breaking this v1 contract.

**Scope:**

- [x] Backend API changes
  - New `IQualityClient` typed HttpClient (interface + implementation)
  - New `GET /api/v1/quality-holds/active-check` endpoint on Quality.API
  - `PickListService.GenerateAsync` adds a per-product hold check after the existing stock-availability gate
  - New error code constant `FulfillmentErrorCodes.ProductOnQualityHold` (`PRODUCT_ON_QUALITY_HOLD`)
- [ ] Database schema changes — none. The check reads existing `QualityHold` rows on Quality.API; no Fulfillment-side persistence is added.
- [x] Frontend changes — i18n entry `errors.PRODUCT_ON_QUALITY_HOLD` in `en.ts` + `bg.ts`
- [x] Configuration changes — new `Services:Quality:BaseAddress` key in `Warehouse.Fulfillment.API/appsettings.json.template`

**Out of scope (deferred — documented as known v1 limitations):**

- **Hold-aware reservation / picking AFTER pick list is generated.** A hold placed *between* pick-list generation and pick confirmation does NOT retroactively block confirmation in v1. The held material can still be picked because the pick list already exists. A follow-up CHG can add per-line revalidation inside `PickListService.ConfirmPickAsync`. Documented as v1 limitation; the time window is bounded by typical pick-list cycle time (minutes to hours).
- **Batch / location-scoped enforcement.** v1 is **product-and-warehouse scoped** — the strictest interpretation. If ANY active hold exists for `(WarehouseId, ProductId)` regardless of the hold's `BatchId` or `LocationId`, picking is blocked for that product. Per-batch and per-location resolution (which would allow picking from a different batch when only one batch is held) is reserved for v2, after the reservation pipeline learns which batch a pick line will draw from.
- **Caching of the active-check response.** Quality holds change frequently relative to pick-list generation; stale "no hold" reads would let held material ship — a worse outcome than the latency cost of a fresh check on every generation. This CHG explicitly forbids caching the active-check response per `CLAUDE.md` §0.3 A "Caching" (transactional data MUST NOT be cached).
- **Customer Return / Supplier Return enforcement.** Returns are inbound material flows; quality holds exist precisely to keep material inside the warehouse until cleared. Blocking inbound flows would be counter-productive. Scope is strictly outbound pick lists.
- **Shipment-creation enforcement.** Shipments are built from already-confirmed pick lists. The pick-list gate enforced here is the canonical block; a redundant shipment-side check is unnecessary in v1.
- **Bulk active-check endpoint.** v1 uses a per-product loop. See Open Question Q1.
- **Hold-aware SPA badging.** The Fulfillment Sales-Order detail view does not surface "this product is on hold" indicators in v1. The 409 error during pick-list generation is the only operator-visible signal. A future SDD-UI CHG can add badges.

**Related specs:**

- `SDD-QUAL-001` §2.4.4 / OQ-4 — v1 deferral that this CHG closes.
- `SDD-QUAL-001` §2.4 — Quality Hold domain model (place / release / list).
- `SDD-FULF-001` §2.2.1 — Pick List Generation behavior. Gains a new MUST rule referencing this CHG.
- `CHG-ENH-007` — Typed-HttpClient pattern (`AddWarehouseHttpClient<TClient,TImpl>` + `forwardBearerToken: true` + Polly resilience). This CHG is the third consumer of that pattern.
- `CHG-ENH-006` — Correlation ID propagation. `IQualityClient` outbound calls inherit `CorrelationIdDelegatingHandler` automatically.
- `CHG-ENH-005` — Error code / ProblemDetails contract. The new code follows the SCREAMING_SNAKE_CASE convention with matching i18n entries in both locales.
- `CHG-ENH-008` — Inbound correlation propagation (consumer side). Not relevant here (pull, not push).
- `SDD-INFRA-001` §2.12 — `AddWarehouseHttpClient` contract.
- `SDD-AUTH-001` — RBAC. The new endpoint reuses the existing `quality-holds:read` permission.

---

## 2. Behavior (RFC 2119)

### 2.1 New Quality.API Endpoint — Active-Hold Check

- **B1.** Quality.API MUST expose a new endpoint `GET /api/v1/quality-holds/active-check` with two **required** query parameters: `warehouseId` (positive `int`) and `productId` (positive `int`).
- **B2.** The endpoint MUST require the existing `quality-holds:read` permission via `[RequirePermission("quality-holds:read")]`. No new RBAC scope is introduced.
- **B3.** The endpoint MUST return `200 OK` with a body of type `ActiveHoldsResponse` (shape defined in §7.1) whether or not active holds exist. An empty result MUST return `hasActiveHold = false`, `activeHoldCount = 0`, `holds = []` — never `404`.
- **B4.** The endpoint MUST consider a hold "active" when **all** of the following are true:
  - `Status == 'Active'` (not yet released)
  - `WarehouseId == :warehouseId` (every hold in v1 is warehouse-scoped — `QualityHold.WarehouseId` is non-nullable in the v1 data model; globally-scoped holds are deferred to v2 — see Out of scope)
  - `ProductId == :productId`
  - `BatchId` and `LocationId` are **ignored** for the v1 match (the strictest interpretation per §1 scope decision)
- **B5.** The response body MUST include for each matched hold an `ActiveHoldSummary` containing `holdId`, `batchId` (nullable), `locationId` (nullable), `reasonCode`, and `placedAtUtc`. The endpoint MUST cap the returned summary list at 50 rows to bound payload size; matched holds beyond the 50th are excluded from `Holds` but counted in `ActiveHoldCount`. The response MUST NOT include personal data beyond what already lives in the existing `QualityHoldDto`.
- **B6.** The endpoint MUST NOT cache the response. Each invocation MUST execute against the live `QualityHold` table.
- **B7.** The endpoint MUST be excluded from any future read-model caching layer (e.g., Redis lookup cache) per `CLAUDE.md` §0.3 A — quality holds are transactional, not lookup, data.

### 2.2 Typed HttpClient — `IQualityClient`

- **B8.** A new interface `IQualityClient` MUST live in `Warehouse.ServiceModel/Clients/` so that any consuming service can reference it without taking a dependency on Quality.API. The implementation `QualityClient` MUST live in `Warehouse.Infrastructure/Clients/` (transport dependencies — Polly, `ErrorCodes` — live there per `CHG-ENH-007` §7.1).
- **B9.** `IQualityClient` MUST expose exactly one method in v1: `Task<Result<ActiveHoldsResponse>> GetActiveHoldsAsync(int warehouseId, int productId, CancellationToken cancellationToken)`.
- **B10.** The client MUST be registered in `Warehouse.Fulfillment.API/Program.cs` via `services.AddWarehouseHttpClient<IQualityClient, QualityClient>(baseAddress, forwardBearerToken: true)`. Caller's JWT MUST be forwarded so the downstream `[RequirePermission("quality-holds:read")]` check evaluates under the originating end user's identity (preserving the audit chain per `SDD-AUTH-001`).
- **B11.** Base address MUST be read from configuration key `Services:Quality:BaseAddress`. The key MUST be present in `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template`.
- **B12.** The client MUST map downstream HTTP responses to `Result<ActiveHoldsResponse>` as follows (mirroring `IInventoryClient`):
  - `200 OK` → `Result.Success(deserialized body)`
  - `401 Unauthorized` → `Result.Failure(SERVICE_UNAVAILABLE, ..., 503)` (caller token missing or rejected — same mapping as `CHG-ENH-007` B18)
  - `BrokenCircuitException`, `HttpRequestException`, `TaskCanceledException`, any other transient failure post-Polly → `Result.Failure(SERVICE_UNAVAILABLE, ..., 503)`
  - Any other non-success status → `Result.Failure(SERVICE_UNAVAILABLE, ..., 503)`
- **B13.** The client MUST NOT throw on documented downstream failures. Exceptions are translated to `Result.Failure` so the calling service routes them through the standard `Result -> ToActionResult -> ProblemDetails` pipeline.
- **B14.** The client MUST accept a `CancellationToken` and propagate it to the underlying `HttpClient.GetAsync` call.

### 2.3 Pick-List Generation — Hold Check

- **B15.** `PickListService.GenerateAsync` (in `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Services/PickListService.cs`) MUST, after the existing warehouse-wide stock-availability check (per `CHG-ENH-007` B13) succeeds, call `IQualityClient.GetActiveHoldsAsync(warehouseId, productId, ct)` exactly once for each **distinct** `ProductId` derived from the sales-order line collection.
- **B16.** The hold check MUST execute **AFTER** the stock-availability check, not before. Rationale: the more specific `PRODUCT_ON_QUALITY_HOLD` failure must surface only when stock would otherwise be sufficient; otherwise operators would receive `INSUFFICIENT_STOCK` for one product, fix it, and then re-attempt only to hit `PRODUCT_ON_QUALITY_HOLD` — two blockers in sequence instead of one. Surfacing the most-specific blocker after the broader gate yields better operator UX.
- **B17.** Per-product iteration MUST short-circuit on the first product that returns `hasActiveHold = true`. The service MUST NOT continue checking remaining products once a hold is detected (consistent with `CHG-ENH-007` B14 per-line short-circuit pattern).
- **B18.** When `GetActiveHoldsAsync` returns `Result.Failure` (any non-success — typically `SERVICE_UNAVAILABLE` from circuit-open or 5xx), the service MUST return that failure unchanged so the controller's `ToActionResult` surfaces `503 Service Unavailable` to the caller. The service MUST NOT proceed with pick-list generation when the hold check is undetermined — a "fail-closed" posture is required because the alternative (assume no hold) would let held material ship under transient Quality.API outage.
- **B19.** On any product that returns `hasActiveHold = true`, the service MUST return `Result<PickListDetailDto>.Failure(FulfillmentErrorCodes.ProductOnQualityHold, "<detail>", 409)` with ProblemDetails `extensions` populated:
  - `productId` (the held product)
  - `warehouseId`
  - `activeHoldCount` (count from the response)
  - `holdIds` (array of `holdId` from the response, max 10 surfaced — enough for the operator to find the holds in the Quality SPA without flooding the response)
- **B20.** The hold check MUST run **BEFORE** `Context.SaveChangesAsync`. No `PickList` row, no `PickListLine` row, and no `StockReservationRequestedEvent` MUST be persisted or published when the hold check fails. The failure path MUST be entirely non-mutating (consistent with the existing pre-`SaveChangesAsync` validation gates per `CHG-ENH-007` §3 cross-field rule).
- **B21.** The hold check MUST run regardless of whether the SO is in `Confirmed` or `Picking` status — both transitions through `GenerateAsync` are subject to the gate.

### 2.4 Resilience and Correlation

- **B22.** Outbound calls from `QualityClient` MUST inherit Polly retry (3 attempts, exponential backoff with jitter, 500ms base), circuit breaker (5 failures in 30s, 15s break), per-attempt timeout (10s), and total request timeout (30s) from `AddWarehouseHttpClient` (`SDD-INFRA-001` §2.12). The client implementation MUST NOT redefine these policies.
- **B23.** The `X-Correlation-ID` header on outbound `IQualityClient` requests MUST be set by `CorrelationIdDelegatingHandler` (`CHG-ENH-006`, `SDD-INFRA-001` §2.3). The client MUST NOT add the header manually.
- **B24.** When the circuit-breaker is open and a request is short-circuited (`BrokenCircuitException`), the client MUST treat the situation identically to "Polly exhausted" — return `SERVICE_UNAVAILABLE` (503). It MUST NOT retry or wait.

### 2.5 Edge Cases

- **B25.** *Sales order with no lines.* `GenerateAsync` MUST short-circuit existing validation (no lines → existing error) before any `IQualityClient` call is made. No hold check is invoked.
- **B26.** *Sales order with multiple lines for the same product.* The hold check MUST be invoked exactly once per **distinct** `ProductId`, not once per line. Duplicates MUST be de-duplicated (e.g., via `LINQ Distinct()` over `request.Lines.Select(l => l.ProductId)`) before the per-product loop.
- **B27.** *Sales order with N distinct products, one of them on hold.* The hold check MUST short-circuit on the first held product and surface that product's ID in the error extensions. The remaining products MUST NOT be queried — the call count is bounded by `[1..N]`.
- **B28.** *Quality.API returns 5xx after Polly retries are exhausted.* `IQualityClient.GetActiveHoldsAsync` returns `Result.Failure(SERVICE_UNAVAILABLE, ..., 503)`. `PickListService.GenerateAsync` MUST propagate this failure unchanged (B18) — no pick list is created, no event is published.
- **B29.** *Quality.API circuit is open.* Identical to B28 — the client returns 503 immediately without retry, the service propagates.
- **B30.** *Hold placed mid-generation race.* If a hold is placed in Quality.API **between** the SO's stock check and the `IQualityClient` call for that product (microsecond window), the check sees the newly placed hold and blocks generation — operator gets an immediate, correct 409. If the hold is placed **after** all `IQualityClient` calls complete but **before** `Context.SaveChangesAsync` finishes, the pick list IS persisted with the stale "no hold" snapshot. This is an acceptable v1 stale read — the alternative (a distributed lock spanning two services) is disproportionate for the low probability. Documented v1 limitation.
- **B31.** *Multiple products on hold.* The first product hit by the iteration short-circuits; the response surfaces only that product's hold. Operator releases or works around the hold and re-attempts; the next held product surfaces. Iterative resolution is acceptable for v1 — the alternative ("show all holds at once") would require continuing the loop past first failure and aggregating results, increasing the typical-case latency for the much more common no-hold path. Documented as v1 behavior.
- **B32.** *Globally-scoped hold (deferred to v2).* In v1 the `QualityHold.WarehouseId` column is non-nullable, so globally-scoped holds cannot be expressed in the data model. A follow-up CHG MUST (a) make `WarehouseId` nullable on `QualityHold` and (b) extend the active-check query to include `WarehouseId IS NULL` matches. Tests for this rule exist in the inventory but are `[Ignore]`'d until v2 ships.

---

## 3. Validation Rules

| #   | Field / Input                                                  | Rule                                                                                            | Error Code                                                          | HTTP |
| --- | -------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- | ------------------------------------------------------------------- | ---- |
| V1  | `GET /api/v1/quality-holds/active-check` query `warehouseId`   | Required, integer, MUST be `> 0`                                                                | `INVALID_WAREHOUSE`                                                 | 400  |
| V2  | `GET /api/v1/quality-holds/active-check` query `productId`     | Required, integer, MUST be `> 0`                                                                | `INVALID_PRODUCT`                                                   | 400  |
| V3  | `GET /api/v1/quality-holds/active-check` caller identity       | MUST hold the `quality-holds:read` permission                                                   | `PERMISSION_DENIED` (existing, surfaced by `[RequirePermission]`)   | 403  |
| V4  | `IQualityClient.GetActiveHoldsAsync` per-call arguments        | Both `warehouseId` and `productId` MUST be `> 0` (asserted at call site; values originate from `SalesOrder.WarehouseId` / `SalesOrderLine.ProductId`, both already validated upstream — no separate validator needed) | (compile-time / upstream)                                          | n/a  |
| V5  | `PickListService.GenerateAsync` — hold check sequencing        | MUST execute AFTER stock-availability check (B16) and BEFORE `Context.SaveChangesAsync` (B20)   | n/a — order-of-operations rule                                       | n/a  |
| V6  | `PickListService.GenerateAsync` — distinct-product de-duplication | MUST call `IQualityClient.GetActiveHoldsAsync` at most once per distinct `(WarehouseId, ProductId)` pair                                                  | n/a — performance rule (testable via mock call count)                | n/a  |

**Cross-field rule:** The hold check (V5) MUST short-circuit pick-list generation entirely on the first held product. No pick list, no pick list lines, and no `StockReservationRequestedEvent` MUST be persisted or published when the check fails.

**State-based rule:** The hold check applies to SOs in both `Confirmed` and `Picking` status (B21). Other statuses are rejected upstream by the existing `SO_NOT_PICKABLE` gate.

---

## 4. Error Rules

| #   | Condition                                                                                                | HTTP Status | Error Code (constant)                                                            | Message (developer English)                                                                                                  |
| --- | -------------------------------------------------------------------------------------------------------- | ----------- | -------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| E1  | `IQualityClient.GetActiveHoldsAsync` returns `Result.Success` with `hasActiveHold = true`                | 409         | `FulfillmentErrorCodes.ProductOnQualityHold` (`PRODUCT_ON_QUALITY_HOLD`) — **NEW** | `"Product {productId} has {n} active quality hold(s) in warehouse {w} and cannot be picked."` (frontend renders the localized message; the developer-English wording is intentionally short — the localized i18n string carries the call-to-action) |
| E2  | `IQualityClient.GetActiveHoldsAsync` returns `Result.Failure(SERVICE_UNAVAILABLE, ..., 503)`             | 503         | `CommonErrorCodes.ServiceUnavailable` (`SERVICE_UNAVAILABLE`) — existing, see `CHG-ENH-007` E6 | `"Downstream service Quality is unavailable. Please retry shortly."`                                                         |
| E3  | `GET /api/v1/quality-holds/active-check` called with invalid query (V1 / V2)                              | 400         | `INVALID_WAREHOUSE` / `INVALID_PRODUCT` (existing on Quality side)               | per existing Quality validator templates                                                                                     |
| E4  | `GET /api/v1/quality-holds/active-check` called without `quality-holds:read`                              | 403         | `PERMISSION_DENIED` (existing)                                                   | Surfaced by `[RequirePermission]` infrastructure                                                                             |

**ProblemDetails mapping (per `CHG-ENH-005`):**

- `type` = `"https://warehouse.local/errors/{ERROR_CODE}"`
- `title` = machine code (SCREAMING_SNAKE_CASE)
- `detail` = developer English from the message column
- `extensions` for E1 populated with `productId`, `warehouseId`, `activeHoldCount`, `holdIds` (max 10)

**Frontend i18n (`CHG-ENH-005` Group F):** The new error code `PRODUCT_ON_QUALITY_HOLD` MUST have a matching `errors.PRODUCT_ON_QUALITY_HOLD` entry added to BOTH `frontend/src/shared/i18n/locales/en.ts` and `frontend/src/shared/i18n/locales/bg.ts` in the SAME PR. Suggested copy:

- en: `"This product is on an active quality hold. Release the hold before generating a pick list."`
- bg: `"Този продукт е на активно качествено задържане. Освободете задържането, преди да генерирате пик лист."`

`SERVICE_UNAVAILABLE` already has i18n entries (added by `CHG-ENH-007`); no changes there.

---

## 5. Versioning Notes

- **v1** — Initial change specification.

**API version impact:** No version bump.

The new `GET /api/v1/quality-holds/active-check` endpoint is purely additive on the Quality.API side. The Fulfillment-side change is a **behavioural tightening** of an existing endpoint (`POST /api/v1/pick-lists`): requests that previously succeeded when the requested product had a hold will now fail with `409 PRODUCT_ON_QUALITY_HOLD`. Because v1 of Quality publishes-only and no consumer side existed, **no caller has ever relied on the prior lax behavior** — there is no breakage of an established contract.

**Database migration required:** No.

**Configuration changes:** Yes.

- `Services:Quality:BaseAddress` — required in `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template`.

Per `CLAUDE.md` §0.1 "Configuration File Policy", the `.template` file MUST be updated in the same PR. Real `appsettings.json` is gitignored.

**Backwards compatibility:** Behavioural broadening — see "API version impact" above. JSON contracts on existing endpoints remain unchanged; runtime behaviour is stricter (the new 409 was previously impossible). The change adds one new endpoint (`GET /quality-holds/active-check`), one new error code (`PRODUCT_ON_QUALITY_HOLD`), one new configuration key, and one new typed-client registration.

---

## 6. Test Plan

### Unit Tests — Quality.API Controller / Service

- [ ] `[Integration] QualityHoldsController_GetActiveCheck_NoHolds_Returns200WithEmpty` covers the controller happy-path end-to-end; the project precedent (Production / Purchasing) does not maintain dedicated controller unit tests, so this single integration test replaces the planned unit variant.
- [ ] `[Unit] QualityHoldService_GetActiveHoldsAsync_NoActiveHolds_ReturnsEmpty200` — given no `QualityHold` rows matching `(warehouseId, productId)`, returns `hasActiveHold = false`, `activeHoldCount = 0`, `holds = []`.
- [ ] `[Unit] QualityHoldService_GetActiveHoldsAsync_OneActiveHold_ReturnsTrueWithSummary` — given one matching `Status='Active'` row, returns `hasActiveHold = true`, `activeHoldCount = 1`, single `ActiveHoldSummary`.
- [ ] `[Unit] QualityHoldService_GetActiveHoldsAsync_ReleasedHold_NotReturned` — `Status='Released'` row is excluded from the result.
- [ ] `[Unit] QualityHoldService_GetActiveHoldsAsync_DifferentWarehouse_NotReturned` — a warehouse-scoped hold on a different `WarehouseId` is excluded.
- [ ] `[Unit] QualityHoldService_GetActiveHoldsAsync_GlobalHold_ReturnedForAnyWarehouse` — a hold with `WarehouseId IS NULL` is returned regardless of caller's `warehouseId`.
- [ ] `[Unit] QualityHoldService_GetActiveHoldsAsync_IgnoresBatchAndLocationFilters` — given two active holds for the same `(WarehouseId, ProductId)` differing only in `BatchId`/`LocationId`, both are returned.

### Unit Tests — IQualityClient (`Warehouse.Infrastructure.Tests`)

- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_Maps200ToSuccess` — `HttpClient` mocked via `DelegatingHandler` returns `200` + JSON body; assert deserialization preserves `hasActiveHold`, `activeHoldCount`, `holds[]`.
- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_Maps401ToServiceUnavailable` — `401` from downstream (caller token rejected) maps to `Result.Failure("SERVICE_UNAVAILABLE", ..., 503)`.
- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_Maps500ToServiceUnavailable` — `500` from downstream maps to `503 SERVICE_UNAVAILABLE`.
- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_BrokenCircuitException_MappedToServiceUnavailable` — `BrokenCircuitException` thrown by Polly is caught and surfaced as `503 SERVICE_UNAVAILABLE`.
- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_HttpRequestException_MappedToServiceUnavailable` — network exception mapped to `503`.
- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_TaskCanceledException_MappedToServiceUnavailable` — Polly timeout exception mapped to `503`.
- [ ] `[Unit] QualityClient_GetActiveHoldsAsync_PassesQueryParameters` — outbound `HttpRequestMessage.RequestUri` contains `warehouseId={w}` and `productId={p}` exactly once each.
- [ ] `[Unit] AddWarehouseHttpClient_IQualityClient_RegistersWithBearerTokenForwarding` — DI integration assertion that `IQualityClient` is registered with `forwardBearerToken: true` (handler chain inspection mirrors `CHG-ENH-007` test pattern).

### Unit Tests — PickListService.GenerateAsync

- [ ] `[Unit] PickListService_GenerateAsync_NoProductsOnHold_GeneratesSuccessfully` — mock `IQualityClient` to return `hasActiveHold = false` for every product; assert pick list is persisted and `StockReservationRequestedEvent` is published.
- [ ] `[Unit] PickListService_GenerateAsync_OneProductOnHold_Returns409WithProductOnQualityHold` — SO with two distinct products; mock client to return `hasActiveHold = true` for the second; assert `Result.Failure` with `PRODUCT_ON_QUALITY_HOLD` and `409`; assert no `PickList` row is persisted and no event is published; assert `extensions` includes `productId` (= second product), `warehouseId`, `activeHoldCount`, `holdIds`.
- [ ] `[Unit] PickListService_GenerateAsync_FirstProductOnHold_ShortCircuits` — first product returns `hasActiveHold = true`; assert `IQualityClient.GetActiveHoldsAsync` is invoked exactly once (subsequent products NOT queried) — verifies B17.
- [ ] `[Unit] PickListService_GenerateAsync_DuplicateProductLines_DeduplicatesClientCalls` — SO with three lines referencing the same `ProductId`; assert `IQualityClient.GetActiveHoldsAsync` is invoked exactly once for that product (B26).
- [ ] `[Unit] PickListService_GenerateAsync_HoldCheckAfterStockCheck` — SO line has insufficient stock AND its product is on hold; assert `INSUFFICIENT_STOCK` is returned (not `PRODUCT_ON_QUALITY_HOLD`) — verifies B16 ordering. Assert `IQualityClient.GetActiveHoldsAsync` is NOT invoked when the stock check already failed (a tighter optimisation but acceptable; if the implementation invokes after stock-check failure too, the assertion can be loosened — see Open Question Q1).
- [ ] `[Unit] PickListService_GenerateAsync_QualityClientReturnsServiceUnavailable_PropagatesFailure` — mock client to return `Result.Failure("SERVICE_UNAVAILABLE", ..., 503)` on the first product; assert service returns `503 SERVICE_UNAVAILABLE`; assert no pick list is persisted and no event is published (B18 fail-closed).
- [ ] `[Unit] PickListService_GenerateAsync_QualityClientCircuitOpen_PropagatesFailure` — same as above with `BrokenCircuitException` simulation surfaced via `Result.Failure("SERVICE_UNAVAILABLE")`; assert 503 propagation.
- [ ] `[Unit] PickListService_GenerateAsync_NoPersistenceOnHoldFailure` — verify `Context.SaveChangesAsync` is never invoked when the hold check fails (B20). Use a tracking `DbContext` or a Moq.Verify on a wrapper.
- [ ] `[Unit] PickListService_GenerateAsync_PicikingStatusSo_StillSubjectToHoldCheck` — SO in `Picking` status with a second pick-list generation request; assert the hold check is still invoked (B21).
- [ ] `[Unit] PickListService_GenerateAsync_GlobalHold_BlocksAnyWarehouse` — mock client to return a hold whose `WarehouseId` is null in `ActiveHoldSummary`; assert 409.

### Integration Tests — Quality.API Endpoint

- [ ] `[Integration] QualityHoldsController_GetActiveCheck_NoHolds_Returns200WithEmpty` — seed an empty `QualityHold` table; HTTP `GET /api/v1/quality-holds/active-check?warehouseId=1&productId=1`; assert `200` + empty response body.
- [ ] `[Integration] QualityHoldsController_GetActiveCheck_WithActiveHold_Returns200WithSummary` — seed one `Status='Active'` row; assert `200` with `hasActiveHold = true`, `activeHoldCount = 1`, and the seeded hold's `holdId` / `placedAtUtc` / `reasonCode` in the response.
- [ ] `[Integration] QualityHoldsController_GetActiveCheck_WithoutPermission_Returns403` — caller without `quality-holds:read` MUST receive `403`.
- [ ] `[Integration] QualityHoldsController_GetActiveCheck_InvalidWarehouseId_Returns400` — `warehouseId=0` MUST surface FluentValidation failure with `INVALID_WAREHOUSE` code.
- [ ] `[Integration] QualityHoldsController_GetActiveCheck_InvalidProductId_Returns400` — `productId=-1` MUST surface FluentValidation failure with `INVALID_PRODUCT` code.

### Integration Tests — PickListsController (deferred consistent with `CHG-ENH-007` precedent)

- [ ] **Deferred.** Per the Fulfillment integration-test deferral documented in `CHG-ENH-007` §6 and `MICROSERVICES-PLAN.md` "Deferred Items", integration tests against a stood-up Quality.API instance are out of scope for this change. When the integration test base lands, add:
  - `[Integration] PickListsController_Generate_ProductOnHold_Returns409`
  - `[Integration] PickListsController_Generate_QualityServiceDown_Returns503`
  - `[Integration] PickListsController_Generate_NoHolds_Returns201`

---

## 7. Detailed Design

### 7.1 New DTO and Client Interface

```csharp
// src/Warehouse.ServiceModel/DTOs/Quality/ActiveHoldsResponse.cs
namespace Warehouse.ServiceModel.DTOs.Quality;

public sealed record ActiveHoldsResponse
{
    public required int WarehouseId { get; init; }
    public required int ProductId { get; init; }
    public required bool HasActiveHold { get; init; }
    public required int ActiveHoldCount { get; init; }
    public required IReadOnlyList<ActiveHoldSummary> Holds { get; init; }
}

public sealed record ActiveHoldSummary
{
    public required int HoldId { get; init; }
    public int? BatchId { get; init; }
    public int? LocationId { get; init; }
    public required string ReasonCode { get; init; }
    public required DateTime PlacedAtUtc { get; init; }
}

// src/Warehouse.ServiceModel/Clients/IQualityClient.cs
namespace Warehouse.ServiceModel.Clients;

public interface IQualityClient
{
    /// <summary>
    /// Returns the set of active quality holds matching (warehouseId, productId).
    /// Globally-scoped holds (WarehouseId IS NULL on the QualityHold row) match every warehouseId.
    /// BatchId and LocationId on the underlying hold are ignored for v1 matching.
    /// </summary>
    Task<Result<ActiveHoldsResponse>> GetActiveHoldsAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken);
}
```

### 7.2 Client Implementation Sketch

```csharp
// src/Warehouse.Infrastructure/Clients/QualityClient.cs
namespace Warehouse.Infrastructure.Clients;

internal sealed class QualityClient : IQualityClient
{
    private readonly HttpClient _http;
    private readonly ILogger<QualityClient> _logger;

    public QualityClient(HttpClient http, ILogger<QualityClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<Result<ActiveHoldsResponse>> GetActiveHoldsAsync(
        int warehouseId,
        int productId,
        CancellationToken cancellationToken)
    {
        try
        {
            string requestUri = $"api/v1/quality-holds/active-check?warehouseId={warehouseId}&productId={productId}";
            HttpResponseMessage response = await _http.GetAsync(requestUri, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.OK)
            {
                ActiveHoldsResponse? body = await response.Content
                    .ReadFromJsonAsync<ActiveHoldsResponse>(cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                return Result<ActiveHoldsResponse>.Success(body!);
            }

            // 401 (caller token rejected), 5xx, anything else → SERVICE_UNAVAILABLE
            return Result<ActiveHoldsResponse>.Failure(
                CommonErrorCodes.ServiceUnavailable,
                "Downstream service Quality is unavailable. Please retry shortly.",
                503);
        }
        catch (BrokenCircuitException)
        {
            return Result<ActiveHoldsResponse>.Failure(CommonErrorCodes.ServiceUnavailable, "...", 503);
        }
        catch (HttpRequestException)
        {
            return Result<ActiveHoldsResponse>.Failure(CommonErrorCodes.ServiceUnavailable, "...", 503);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<ActiveHoldsResponse>.Failure(CommonErrorCodes.ServiceUnavailable, "...", 503);
        }
    }
}
```

### 7.3 Quality.API Endpoint and Service

Route: `GET /api/v1/quality-holds/active-check?warehouseId={int}&productId={int}`
Controller: `Warehouse.Quality.API/Controllers/QualityHoldsController.cs` — new action `GetActiveCheckAsync([FromQuery] int warehouseId, [FromQuery] int productId, CancellationToken ct)`.
Permission: `[RequirePermission("quality-holds:read")]`.
Service method: `IQualityHoldService.GetActiveHoldsAsync(int warehouseId, int productId, CancellationToken ct) : Task<Result<ActiveHoldsResponse>>`.

EF query sketch (no caching, no `AsNoTracking` opinion either way — leave to implementator):

```csharp
List<QualityHold> rows = await _db.QualityHolds
    .Where(h => h.ProductId == productId
        && h.Status == QualityHoldStatus.Active
        && (h.WarehouseId == warehouseId || h.WarehouseId == null))
    .OrderByDescending(h => h.PlacedAtUtc)
    .Take(50)  // bounded — operator-facing summary, not full pagination
    .ToListAsync(ct)
    .ConfigureAwait(false);
```

FluentValidation for query parameters (`GetActiveCheckRequestValidator` or inline `[Range]`):

```csharp
RuleFor(x => x.WarehouseId).GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidWarehouse);
RuleFor(x => x.ProductId).GreaterThan(0).WithErrorCode(QualityErrorCodes.InvalidProduct);
```

(Constants already exist in `QualityErrorCodes.cs` — no new error codes on the Quality side.)

### 7.4 PickListService.GenerateAsync — Hold Check Insertion

After the existing stock-availability loop (per `CHG-ENH-007` B13) returns success, before `_db.PickLists.Add(...)` / `SaveChangesAsync`:

```csharp
IReadOnlyList<int> distinctProductIds = request.Lines
    .Select(l => l.ProductId)
    .Distinct()
    .ToArray();

foreach (int productId in distinctProductIds)
{
    Result<ActiveHoldsResponse> holdResult = await _qualityClient
        .GetActiveHoldsAsync(salesOrder.WarehouseId, productId, cancellationToken)
        .ConfigureAwait(false);

    if (!holdResult.IsSuccess)
    {
        // Service-unavailable, etc. — propagate unchanged (B18 fail-closed).
        return Result<PickListDetailDto>.Failure(
            holdResult.ErrorCode!,
            holdResult.ErrorMessage!,
            holdResult.StatusCode!.Value);
    }

    if (holdResult.Value!.HasActiveHold)
    {
        Dictionary<string, object?> extensions = new()
        {
            ["productId"] = productId,
            ["warehouseId"] = salesOrder.WarehouseId,
            ["activeHoldCount"] = holdResult.Value.ActiveHoldCount,
            ["holdIds"] = holdResult.Value.Holds.Take(10).Select(h => h.HoldId).ToArray()
        };

        return Result<PickListDetailDto>.Failure(
            FulfillmentErrorCodes.ProductOnQualityHold,
            $"Product {productId} is on an active quality hold in warehouse {salesOrder.WarehouseId} ({holdResult.Value.ActiveHoldCount} hold(s)). Release the hold(s) before generating a pick list.",
            409,
            extensions);
    }
}
```

The 50-line method limit applies — implementator MAY extract the hold-check loop into a private helper `EnsureNoQualityHoldAsync(SalesOrder so, IEnumerable<int> productIds, CancellationToken ct) : Task<Result>` to keep `GenerateAsync` readable.

### 7.5 Error Code Constant Addition

`src/Warehouse.Common/ErrorCodes/FulfillmentErrorCodes.cs`:

```csharp
public const string ProductOnQualityHold = "PRODUCT_ON_QUALITY_HOLD";
```

### 7.6 DI Composition

In `src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/Program.cs`, alongside existing `IInventoryClient` and `ICustomerClient` registrations:

```csharp
builder.Services.AddWarehouseHttpClient<IQualityClient, QualityClient>(
    builder.Configuration["Services:Quality:BaseAddress"]
        ?? throw new InvalidOperationException("Services:Quality:BaseAddress not configured."),
    forwardBearerToken: true);
```

`PickListService` constructor gains an `IQualityClient _qualityClient` dependency.

### 7.7 Configuration Template Addition

`src/Interfaces/Fulfillment/Warehouse.Fulfillment.API/appsettings.json.template` — add to the existing `Services` section (already containing `Inventory` and `Customers` keys from `CHG-ENH-007`):

```json
"Services": {
  "Inventory": { "BaseAddress": "http://localhost:5003" },
  "Customers": { "BaseAddress": "http://localhost:5002" },
  "Quality": { "BaseAddress": "http://localhost:5009" }
}
```

Port 5009 matches `.claude/context/config.md` for Quality.API.

### 7.8 Affected System Specs (Phase 2 reflective updates — NOT part of this spec)

The implementator phase MUST update the following system specs in the same PR:

| Spec ID                | Update Type           | Change                                                                                                                                                                                                                  |
| ---------------------- | --------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `SDD-QUAL-001` §2.4.4 | Reflective            | Mark "consumer-side enforcement" as **resolved by CHG-FEAT-009 (Fulfillment pick-list generation)**. Keep the publish-only narrative for v1 of the Quality service itself; clarify the downstream is now wired.        |
| `SDD-QUAL-001` §7.1   | Authoritative addition| Add the new `GET /api/v1/quality-holds/active-check` endpoint to the API table with `quality-holds:read` permission.                                                                                                   |
| `SDD-QUAL-001` OQ-4   | Reflective            | Mark OQ-4 as resolved (consumer-side enforcement landed for the outbound pick-list flow; other downstream consumers — Shipments, Inventory reservations — remain out of scope).                                         |
| `SDD-FULF-001` §2.2.1 | Authoritative addition| Add a new bullet under "Generate Pick List": "The system MUST refuse pick-list generation when any product line references a product that is on an active quality hold in the SO's warehouse, returning HTTP 409 with code `PRODUCT_ON_QUALITY_HOLD`. The hold check runs AFTER the stock-availability gate and BEFORE `SaveChangesAsync`. See CHG-FEAT-009." |
| `SDD-INFRA-001` §2.12 | Reflective            | The "Currently no consumers exist for `forwardBearerToken: true` path of `AddWarehouseHttpClient`" sentence (or equivalent) updated to list `IQualityClient` alongside `IInventoryClient` / `ICustomerClient`.          |
| `CHG-ENH-007`         | Reflective            | The typed-client roster is extended; the change is the third consumer of the pattern.                                                                                                                                  |
| `cross-reference-map.md` | Authoritative addition | New `CHG-FEAT-009` section enumerating affected source files (controller, service, client interface, client implementation, error codes, config template, i18n locales) and reflective spec touchpoints.            |

---

## Migration Plan

1. **Pre-deployment:** Provision `Services:Quality:BaseAddress` in each environment's secret store / config map. Verify Quality.API is reachable from Fulfillment.API pods (internal DNS or service mesh). Pre-stage the new `FulfillmentErrorCodes.ProductOnQualityHold` constant and its i18n entries.
2. **Deployment:** Ship Quality.API (new endpoint) and Fulfillment.API (client + hold check) together. They are independent of each other's deployment order — the new endpoint is purely additive on the Quality side, and the new Fulfillment client only fires on `POST /api/v1/pick-lists`. Frontend i18n entries ship in the same PR.
3. **Post-deployment:** Monitor the 409 rate on `POST /api/v1/pick-lists` and the new `PRODUCT_ON_QUALITY_HOLD` log signature for 48h. A small steady-state rate is expected (any sales order targeting held material). 503 rate on the same endpoint MUST remain near zero — sustained 503 indicates Quality.API health or DNS misconfiguration. Track Quality.API circuit-breaker open events for the same window.
4. **Rollback:** Revert Fulfillment.API to the previous image. The hold check vanishes, behaviour relaxes to the previous "advisory-only" state. The new Quality.API endpoint can stay (harmless) or also be reverted. No database state to undo. Frontend i18n entries can stay.

---

## Open Questions

- [ ] **Q1.** Should the active-check be invoked per-product in a tight loop (current proposal, B15/B17) or batched into a single `POST /api/v1/quality-holds/active-check/bulk` taking a list of `(warehouseId, productId)` pairs? **Recommendation:** per-product loop in v1. The typical pick list has fewer than 20 distinct products; Polly retry costs are bounded; circuit-breaker behavior is well-defined per-call. A bulk endpoint would (a) introduce a second route to maintain, (b) require its own validator, (c) change the failure-shape (partial results), and (d) save at most ~19 round trips on the worst-case pick list — for a sub-50ms per-call budget that is rarely material. Revisit if profiling shows pick-list generation latency dominated by sequential hold checks.

- [x] **Q2. Resolved (Phase 2).** `PickListService.GenerateAsync` skips the hold check when the stock-availability check has already failed (the existing per-product loop returns immediately on `INSUFFICIENT_STOCK` and never enters the hold-check branch). Behavior confirmed by `PickListService_GenerateAsync_HoldCheckAfterStockCheck` test. No code change required.

---
