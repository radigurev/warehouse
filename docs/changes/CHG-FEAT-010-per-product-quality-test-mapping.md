# CHG-FEAT-010 — Per-Product Quality Test Requirement Mapping

> Status: Active
> Last updated: 2026-05-26
> Owner: TBD
> Priority: P2
> Version: v1
> 2026-12-30: the `RequiresInspection` pre-check (B36, B37) is superseded by SDD-QUAL-001 §2.2.4. The requirement rows alone decide.

## 1. Context & Scope

**ISA-95 conformance:** This change tightens the Warehouse system's adherence to ISA-95 Part 3 §6.6 (Quality Test Execution Management — *Quality Test Definition* and *Quality Test Request*). The standard's notion of a *Quality Test Request* presumes that the set of tests applied to a given material is **deterministic and product-bound**, not "every test currently active in the catalog". This CHG closes the divergence by introducing an explicit product-to-test mapping that the Quality consumers consult when materialising inspection orders from Goods Receipt and Production Output events.

**Why this change is needed (v1 deferral history):**

`SDD-QUAL-001` v1 shipped two MassTransit consumers — `GoodsReceiptCompletedEventConsumer` and `ProductionOutputEventConsumer` — that, on receipt of an upstream lifecycle event, attach **every** currently-`Active` `QualityTest` to the generated `InspectionOrder` as inspection lines. The consumers carry a `// TODO(OQ-3)` comment marking the placeholder. `SDD-QUAL-001` Open Question OQ-3 explicitly carries forward the deferral:

> *"Consumer-driven inspection-line auto-population currently associates every currently-Active `QualityTest` with each inspectable line (Cartesian product); per-product `RequiredTests` mapping is deferred to a future CHG."*

In real deployments most operators want a small, targeted subset of tests per product. "Tensile strength" applies to steel rods, not to bubble wrap; "PH measurement" applies to liquid coolant, not to bearings. The Cartesian default is wasteful (it forces inspectors to mark N tests Pass/Inconclusive when only K matter), and operationally incorrect: a quality engineer cannot retire an unused test catalogue-wide because that would break inspections for products that legitimately need it. This CHG resolves OQ-3 by introducing a per-product test-requirement mapping that the consumers consult.

**Architectural decision (locked as MUST):**

A new EF entity `ProductQualityTestRequirement` in `Warehouse.Quality.DBModel/Models/` maps the tuple `(ProductId, QualityTestId)` with the following columns:

- `Id` — `INT IDENTITY` primary key.
- `ProductId` — `INT NOT NULL`, cross-context foreign reference to `Inventory.Products`. **No physical FK** (cross-database, cross-context per `SDD-INV-001` boundary rules). Validated at write time via `IInventoryClient.GetProductByIdAsync`.
- `QualityTestId` — `INT NOT NULL`, FK to `quality.QualityTests(Id)` with `ON DELETE NO ACTION`.
- `RequiredOn` — `nvarchar(20) NOT NULL`. Enum (`QualityTestRequirementScope`) with values `GoodsReceipt`, `ProductionOutput`, `Both`. Scopes the requirement to the consumer trigger source.
- `IsActive` — `bit NOT NULL DEFAULT 1`. Soft-deactivation: the row is never hard-deleted; unlink sets `IsActive = false`, preserving an append-only audit trail.
- `CreatedAtUtc`, `CreatedByUserId`, `DeactivatedAtUtc`, `DeactivatedByUserId` — audit columns.

**Indexes:**
- `UQ_ProductQualityTestRequirements_Product_Test_Active` — **filtered** unique index on `(ProductId, QualityTestId) WHERE IsActive = 1`. Soft-deactivated rows do NOT occupy the filtered slot. The service-side re-link path locates the existing row by `(ProductId, QualityTestId)` regardless of `IsActive` and re-activates it in place (sets `IsActive = true`, clears `DeactivatedAtUtc`) — the system MUST NOT insert a second row.
- `IX_ProductQualityTestRequirements_ProductId` — non-unique on `(ProductId)` for the consumer hot-path query.
- `IX_ProductQualityTestRequirements_QualityTestId` — non-unique on `(QualityTestId)` for the future reverse-lookup endpoint (out of scope for v1).

The Quality DbContext owns this mapping table because the relationship is fundamentally a Quality concern (which tests apply to which product). Product CRUD remains in Inventory; `ProductId` is referenced as a plain integer per the existing cross-context pattern (`SDD-INV-001`, `SDD-INFRA-001` §2.x).

**Scope:**

- [x] Backend API changes
  - New EF entity `ProductQualityTestRequirement` (`Warehouse.Quality.DBModel/Models/ProductQualityTestRequirement.cs`)
  - New Fluent API configuration (`ProductQualityTestRequirementConfiguration.cs`) — explicit table name `quality.ProductQualityTestRequirements`, unique index, non-unique indexes
  - New service `IProductQualityTestRequirementService` + `ProductQualityTestRequirementService`
  - New controller actions on a `ProductQualityTestsController` (route `api/v1/products/{productId}/quality-tests`)
  - Behavior change in `GoodsReceiptCompletedEventConsumer.BuildInitialLinesAsync` and `ProductionOutputEventConsumer.BuildInitialLinesAsync` — replace the unfiltered active-test query with a join against the new mapping table
  - Replace the `// TODO(OQ-3)` comments in both consumers
- [x] Database schema changes — new table `quality.ProductQualityTestRequirements`. EF Core migration `AddProductQualityTestRequirements`.
- [x] Configuration changes — new optional feature flag `Quality:SeedRequirementsFromExistingTests` (default `false`) controlling one-time backfill on first migration apply.
- [ ] Frontend changes — **NONE for v1**. Admin SPA UI for managing per-product test requirements is deferred to a follow-up SDD-UI change.
- [x] New error codes — `PRODUCT_TEST_REQUIREMENT_NOT_FOUND`, `DUPLICATE_PRODUCT_TEST_REQUIREMENT`, `QT_NOT_ACTIVE_FOR_REQUIREMENT`, `INVALID_QT_REQUIREMENT_SCOPE` added to `QualityErrorCodes`. i18n entries in `frontend/src/shared/i18n/locales/en.ts` and `bg.ts`.

**Out of scope (deferred to follow-up specs):**

- **Admin SPA UI for managing per-product test requirements.** A follow-up `SDD-UI-007-quality-spa` change will add a "Required Tests" tab to the Product detail page surfacing the new endpoints. v1 ships the API only; in v1 operators populate the mapping via direct API calls (Postman, scripts) or via the optional seeding flag.
- **Reverse-lookup endpoint** (`GET /api/v1/quality-tests/{id}/products`). Useful for "which products require this test?" admin views but not required for the consumer hot-path. Defer to v2.
- **Test-version pinning.** v1 binds the requirement to a `QualityTestId` (the row), not to `(Code, Version)`. When `POST /api/v1/quality-tests/{id}/new-version` creates a new version (per `SDD-QUAL-001` §2.1.5), the existing requirement row continues to reference the **prior version's `Id`** unchanged. Operators must explicitly create a new requirement for the new version row. Per-version pinning (i.e., automatically following the latest active version of a code) is reserved for a future CHG.
- **Cross-product test groups / inheritance.** v1 is flat per-product. Bulk-applying a test to "all products in category X" or "all products in BOM Y" is reserved for a future CHG.
- **`Manual` scope on `RequiredOn`.** Manual inspection orders (`POST /api/v1/inspection-orders` with `TriggerSource = Manual`) are by definition operator-driven — the operator explicitly picks the inspection lines from the SPA. The requirement table only constrains consumer-driven orders. See Open Question Q1.

**Backwards compatibility — behavioral change risk (operator-visible):**

This is a **behavioral CHANGE**, not a behavioral broadening. Existing operators who today rely on the implicit "all-Active tests applied" default will, after deployment, see **zero inspections created** for any product that does NOT have at least one row in `ProductQualityTestRequirements`. The consumer MUST NOT create an `InspectionOrder` when no requirement rows match (see B7) — instead, it logs Information and returns early.

To avoid blindsiding existing deployments, this CHG ships a **dedicated admin bulk endpoint** `POST /api/v1/admin/quality-test-requirements/bulk` (permission `quality-tests:update`) that accepts `{ productIds[], qualityTestIds[], requiredOn }` and creates the Cartesian product of all (productId × qualityTestId) requirement rows in a single call, skipping rows that already exist (idempotent re-run is safe). Operators run this once after deploy with their canonical `(productIds, qualityTestIds)` set to backfill the table; subsequent runs do not duplicate. See §7.3 endpoints table and the spec's Migration Plan section. (The earlier sketch of a `Quality:SeedRequirementsFromExistingTests` migration-time feature flag was dropped in favor of this explicit endpoint — the migration `Up()` now only creates the table + indexes with no cross-context seed.)

**Related specs:**

- `SDD-QUAL-001` §2.2.4 / OQ-3 — v1 deferral that this CHG closes.
- `SDD-QUAL-001` §2.2.2, §2.1.4 — Inspection-line creation rules (status `Active` test) inherited unchanged.
- `SDD-QUAL-001` §7.1 — Endpoints table gains three new rows.
- `SDD-QUAL-001` §7.2 — Schema sketch gains the new table.
- `SDD-INV-001` — `Product.RequiresInspection` flag (resolved by OQ-2). The mapping table only makes sense for products with `RequiresInspection = true`, but this CHG does NOT enforce that constraint at link time (see Open Question Q1) — the constraint is enforced by the consumer pre-check (it only runs for inspectable lines per `SDD-QUAL-001` §2.2.4 step 1).
- `CHG-ENH-005` — Error code / ProblemDetails contract. New codes follow SCREAMING_SNAKE_CASE with matching i18n entries.
- `CHG-ENH-007` — Typed-HttpClient pattern. Product validation reuses `IInventoryClient.GetProductByIdAsync`.
- `CHG-FEAT-008` — Inventory-side consumer pattern reference (idempotency via `SourceEventId` — unchanged here).
- `SDD-AUTH-001` — RBAC. The new endpoints reuse existing `quality-tests:read` / `quality-tests:update` permissions.

---

## 2. Behavior (RFC 2119)

### 2.1 New Endpoint — Link a Quality Test to a Product

- **B1.** Quality.API MUST expose `POST /api/v1/products/{productId}/quality-tests` with request body `{ qualityTestId: int, requiredOn: "GoodsReceipt" | "ProductionOutput" | "Both" }`.
- **B2.** The endpoint MUST require the `quality-tests:update` permission via `[RequirePermission("quality-tests:update")]`. No new RBAC scope is introduced.
- **B3.** The endpoint MUST validate that the supplied `productId` resolves successfully via `IInventoryClient.GetProductByIdAsync`. A non-success result (404 from Inventory or `SERVICE_UNAVAILABLE`) MUST surface as HTTP 400 with code `INVALID_INPUT_PRODUCT` (existing constant in `QualityErrorCodes`).
- **B4.** The endpoint MUST validate that `qualityTestId` references an existing `QualityTest` with `Status == Active`. A missing test MUST surface as HTTP 404 with code `QT_NOT_FOUND`; a non-Active test MUST surface as HTTP 409 with code `QT_NOT_ACTIVE_FOR_REQUIREMENT` (NEW). `Draft` and `Retired` tests are both rejected by this rule.
- **B5.** When no row exists for the `(ProductId, QualityTestId)` pair, the endpoint MUST insert a new row with the supplied `RequiredOn`, `IsActive = true`, `CreatedAtUtc = SYSUTCDATETIME()`, and `CreatedByUserId` from the JWT subject. The endpoint MUST return HTTP 201 with the persisted `ProductQualityTestRequirementDto`.
- **B6.** When a row already exists for the pair with `IsActive = true`, the endpoint MUST return HTTP 409 with code `DUPLICATE_PRODUCT_TEST_REQUIREMENT` (NEW). The endpoint MUST NOT update `RequiredOn` on the existing row — operators wishing to change the scope MUST DELETE then POST again (v1 simplification; revisit in v2 with a dedicated `PATCH`).
- **B7.** When a row already exists for the pair with `IsActive = false` (previously unlinked), the endpoint MUST **re-activate** the existing row: set `IsActive = true`, clear `DeactivatedAtUtc` / `DeactivatedByUserId`, overwrite `RequiredOn` with the new value, and record a new `CreatedAtUtc` / `CreatedByUserId` reflecting the re-link action. The endpoint MUST return HTTP 200 (not 201) on re-activation to distinguish from a fresh insert. The unique index on `(ProductId, QualityTestId)` MUST NOT be violated.
- **B8.** The endpoint MUST publish a `QualityEvent` row of type `ProductQualityTestRequirementLinked` and a corresponding `QualityEventOccurredEvent` per `SDD-QUAL-001` §2.6 (fire-and-forget try/catch; the DB transaction still commits on publish failure).

### 2.2 New Endpoint — Unlink a Quality Test from a Product

- **B9.** Quality.API MUST expose `DELETE /api/v1/products/{productId}/quality-tests/{qualityTestId}` with no body.
- **B10.** The endpoint MUST require the `quality-tests:update` permission. No new RBAC scope.
- **B11.** The endpoint MUST locate the matching row by `(ProductId, QualityTestId)`. A missing row OR a row with `IsActive = false` MUST return HTTP 404 with code `PRODUCT_TEST_REQUIREMENT_NOT_FOUND` (NEW) — the operator's intent ("unlink") is already satisfied.
- **B12.** The endpoint MUST **soft-delete**: set `IsActive = false`, set `DeactivatedAtUtc = SYSUTCDATETIME()`, set `DeactivatedByUserId` from the JWT subject. The row MUST NOT be physically deleted (append-only audit trail).
- **B13.** The endpoint MUST publish a `QualityEvent` row of type `ProductQualityTestRequirementUnlinked` and a corresponding `QualityEventOccurredEvent`.
- **B14.** The endpoint MUST return HTTP 204 No Content on success.

### 2.3 New Endpoint — List Requirements for a Product

- **B15.** Quality.API MUST expose `GET /api/v1/products/{productId}/quality-tests` with optional query parameters: `includeInactive` (bool, default `false`), `requiredOn` (one of `GoodsReceipt`, `ProductionOutput`, `Both`, or absent for "any").
- **B16.** The endpoint MUST require the `quality-tests:read` permission. No new RBAC scope.
- **B17.** The endpoint MUST return HTTP 200 with `ProductQualityTestRequirementDto[]` — never 404 for an empty result (consistent with `CHG-FEAT-009` B3 list-endpoint convention).
- **B18.** Each `ProductQualityTestRequirementDto` MUST include: `id`, `productId`, `qualityTestId`, `qualityTestCode`, `qualityTestName`, `requiredOn`, `isActive`, `createdAtUtc`, `deactivatedAtUtc` (nullable). The linked test's status is queryable via `GET /api/v1/quality-tests/{id}` and the consumer-side filter (`qt.Status == Active`) is the authoritative gate, so it is intentionally omitted from this DTO.
- **B19.** When `includeInactive = false` (default), the endpoint MUST exclude rows where `IsActive = false`.
- **B20.** When `requiredOn` is supplied, the endpoint MUST include rows whose `RequiredOn == :requiredOn` AND rows whose `RequiredOn == Both` (Both matches every specific scope). When omitted, all scopes are included.
- **B21.** The endpoint MUST NOT validate `productId` against Inventory (read endpoints are tolerant — an unknown `productId` simply returns an empty list, consistent with the existing `GET /api/v1/inspection-orders` filter convention).

### 2.4 Consumer Behavior Change — Replace All-Active Cartesian Default

- **B22.** `GoodsReceiptCompletedEventConsumer.BuildInitialLinesAsync` MUST, for each inspectable receipt line, query `ProductQualityTestRequirements` joined to `QualityTests` with the following exact predicate:
  ```
  pqtr.ProductId == line.ProductId
    AND pqtr.IsActive == true
    AND (pqtr.RequiredOn == "GoodsReceipt" OR pqtr.RequiredOn == "Both")
    AND qt.Id == pqtr.QualityTestId
    AND qt.Status == "Active"
  ```
- **B23.** `ProductionOutputEventConsumer.BuildInitialLinesAsync` MUST query the same table with the predicate
  ```
  pqtr.ProductId == evt.ProductId
    AND pqtr.IsActive == true
    AND (pqtr.RequiredOn == "ProductionOutput" OR pqtr.RequiredOn == "Both")
    AND qt.Id == pqtr.QualityTestId
    AND qt.Status == "Active"
  ```
- **B24.** Both consumers MUST generate exactly one `AddInspectionLineRequest` per matched `(line.ProductId, pqtr.QualityTestId)` pair. The `BatchId` and `LocationId` carried on the request mirror the existing v1 behavior (per `SDD-QUAL-001` §2.2.4 step 3 — receipt-line `BatchId`, output `BatchId`/`LocationId`).
- **B25.** When the join returns zero rows for a given inspectable receipt line (Goods Receipt path), the consumer MUST skip that line and continue with the remaining inspectable lines. The InspectionOrder MUST still be created when at least one OTHER line yielded matched requirements.
- **B26.** When the join returns zero rows for the produced product (Production Output path), the consumer MUST **NOT create an InspectionOrder** at all. It MUST log Information `"No quality test requirements configured for Product {ProductId}; skipping inspection order for ProductionOutput {ProductionOutputId}."` and return early. No `QualityEvent`, no `QualityInspectionCreatedEvent`, no DB row.
- **B27.** Similarly, when **every** inspectable receipt line in the Goods Receipt path returns zero matched requirements, the consumer MUST NOT create an `InspectionOrder` and MUST log Information `"No quality test requirements configured for any inspectable line on GoodsReceipt {GoodsReceiptNumber}; skipping."`. This is a behavioral change from the v1 default which would always create the order if at least one inspectable line existed and at least one Active test was in the catalogue.
- **B28.** Both consumers MUST remove the `// TODO(OQ-3)` comment as part of this change.

### 2.5 Edge Cases

- **B29.** *Link a Draft quality test.* `POST /api/v1/products/{productId}/quality-tests` with a `qualityTestId` whose `Status == Draft` MUST return HTTP 409 with code `QT_NOT_ACTIVE_FOR_REQUIREMENT`. Rationale: requirements are operational rules, not design-time stubs.
- **B30.** *Link a Retired quality test.* Same as B29 — HTTP 409 `QT_NOT_ACTIVE_FOR_REQUIREMENT`. Operators wishing to extend a retired test MUST create a new version (`POST /api/v1/quality-tests/{id}/new-version` per `SDD-QUAL-001` §2.1.5), activate it, then link the new row.
- **B31.** *Link to a non-existent product.* HTTP 400 `INVALID_INPUT_PRODUCT` per B3. The `IInventoryClient` 404 is translated to a 400 to match the existing pattern in `InspectionOrderService.CreateAsync` (warehouse / product lookups).
- **B32.** *Link an already-active pair.* HTTP 409 `DUPLICATE_PRODUCT_TEST_REQUIREMENT` per B6.
- **B33.** *Race — concurrent link with concurrent retire.* Operator A calls `POST .../quality-tests` for `qualityTestId = 5`. Operator B calls `POST /api/v1/quality-tests/5/retire` in the same instant. Two outcomes are acceptable (no distributed lock):
  1. Link committed first → mapping persists. A later consumer trigger excludes the retirement because `qt.Status == Active` is false at consume time → no inspection line. No spurious inspection.
  2. Retire committed first → link's `qt.Status == Active` check fails → HTTP 409 `QT_NOT_ACTIVE_FOR_REQUIREMENT`.

  Both outcomes are safe. The link endpoint MUST NOT wrap the check + insert in a serializable transaction; the consumer-side `qt.Status == Active` filter is the canonical safety net.
- **B34.** *Re-link a previously soft-deleted pair.* Per B7 — the existing row is re-activated in place. The unique index is preserved. A fresh `CreatedAtUtc` / `CreatedByUserId` overwrites the row to reflect the new link action; the old `DeactivatedAtUtc` is cleared.
- **B35.** *Unlink a pair that was already inactive.* HTTP 404 `PRODUCT_TEST_REQUIREMENT_NOT_FOUND` per B11 (the operator's intent is already satisfied — idempotent failure).
- **B36.** *Consumer triggered for a product with `RequiresInspection = true` but zero requirements.* Per B26 / B27 — no InspectionOrder created, Information log emitted. This is the documented behavioral change vs v1.
- **B37.** *Consumer triggered for a product with `RequiresInspection = false`.* Unchanged — the existing `ResolveInspectableLinesAsync` filter (Goods Receipt) / `RequiresInspection` check (Production Output) excludes the line BEFORE the requirements query runs (per `SDD-QUAL-001` §2.2.4 step 1 / step 2). No requirements query is issued.
- **B38.** *Consumer race — link committed between requirements query and order persistence.* The consumer runs the requirements query, builds the request, then calls `_orderService.CreateFromConsumerAsync`. If a new link is committed between query and persistence, the new test is NOT included in this order (stale snapshot, acceptable v1 race — the next event will include it). Documented as accepted v1 race.
- **B39.** *Consumer race — unlink committed between requirements query and order persistence.* Same as B38 with the inverse: the test IS included in this order even though the operator just unlinked. Acceptable v1 stale read — operator can cancel the order if needed.
- **B40.** *Seeding flag set on a fresh database with no Products with `RequiresInspection = true`.* The migration MUST treat zero products as zero seed rows — no error, no log warning. The flag is "best-effort backfill", not a precondition check.
- **B41.** *Multiple consumers, same product, same event — already covered by `SourceEventId` idempotency* (per `SDD-QUAL-001` §2.2.5). The requirements-query change does NOT introduce a new race; the unique `SourceEventId` index is the canonical de-duplicator.

---

## 3. Validation Rules

| #   | Field / Input                                                       | Rule                                                                                                                                       | Error Code                                                          | HTTP |
| --- | ------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------- | ---- |
| V1  | `POST .../products/{productId}/quality-tests` route `productId`     | Required, integer, MUST be `> 0`                                                                                                           | `INVALID_INPUT_PRODUCT`                                             | 400  |
| V2  | `POST` body `qualityTestId`                                          | Required, integer, MUST be `> 0`                                                                                                           | `QT_NOT_FOUND`                                                      | 404  |
| V3  | `POST` body `requiredOn`                                             | Required, MUST be one of `GoodsReceipt`, `ProductionOutput`, `Both`. Empty / null / case-insensitive other values rejected.                | `INVALID_QT_REQUIREMENT_SCOPE` (NEW)                                   | 400  |
| V4  | `POST` cross-service product existence                               | `IInventoryClient.GetProductByIdAsync(productId)` MUST return `Result.Success` with a non-null body                                        | `INVALID_INPUT_PRODUCT`                                             | 400  |
| V5  | `POST` quality test existence + status                               | `QualityTest.Id == qualityTestId` MUST exist AND `Status == Active`                                                                        | `QT_NOT_FOUND` (missing) / `QT_NOT_ACTIVE_FOR_REQUIREMENT` (non-Active) | 404 / 409 |
| V6  | `POST` duplicate-active pair                                         | No existing row with `(ProductId, QualityTestId)` and `IsActive = true` MUST exist before insert                                           | `DUPLICATE_PRODUCT_TEST_REQUIREMENT` (NEW)                            | 409  |
| V7  | `DELETE` route parameters                                            | Both `productId` and `qualityTestId` MUST be `> 0`                                                                                          | (FluentValidation default 400)                                      | 400  |
| V8  | `DELETE` existing-active row                                         | A row with `(ProductId, QualityTestId)` and `IsActive = true` MUST exist                                                                   | `PRODUCT_TEST_REQUIREMENT_NOT_FOUND` (NEW)                            | 404  |
| V9  | `GET .../products/{productId}/quality-tests` route `productId`       | MUST be `> 0`. Existence in Inventory is NOT validated (read-tolerant per B21).                                                            | (FluentValidation default 400)                                      | 400  |
| V10 | `GET` query `requiredOn`                                             | When present, MUST be one of `GoodsReceipt`, `ProductionOutput`, `Both`                                                                    | `INVALID_QT_REQUIREMENT_SCOPE`                                         | 400  |
| V11 | Caller identity on `POST` / `DELETE`                                 | MUST hold the `quality-tests:update` permission                                                                                            | `PERMISSION_DENIED` (existing)                                      | 403  |
| V12 | Caller identity on `GET`                                             | MUST hold the `quality-tests:read` permission                                                                                              | `PERMISSION_DENIED` (existing)                                      | 403  |
| V13 | Consumer requirements query                                          | MUST filter `IsActive == true` AND `QualityTest.Status == Active` simultaneously (no partial filter that includes inactive rows)           | n/a — internal correctness                                          | n/a  |
| V14 | Consumer skip-empty rule                                             | MUST NOT create an `InspectionOrder` when the union of matched requirements across all inspectable lines is empty (B26 / B27)              | n/a — internal correctness                                          | n/a  |

**Cross-field rule:** `RequiredOn = Both` MUST match consumer triggers from EITHER `GoodsReceipt` OR `ProductionOutput`. The consumer-side predicate `(RequiredOn == :triggerSource OR RequiredOn == Both)` is the canonical filter; neither consumer may diverge.

**State-based rule:** A `QualityTest` MUST be in `Status == Active` at the moment of the LINK API call (B4) AND at the moment of the consumer's query (B22 / B23). The two checks are independent — a test linked while Active that is later retired is automatically excluded from new inspection orders by the consumer-side `qt.Status == Active` filter. Existing inspection orders that already reference the retired test continue to execute per `SDD-QUAL-001` §2.1.4 (existing rule, unchanged).

---

## 4. Error Rules

| #   | Condition                                                                                                | HTTP Status | Error Code (constant)                                                            | Message (developer English)                                                                                                  |
| --- | -------------------------------------------------------------------------------------------------------- | ----------- | -------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| E1  | `POST` with non-existent `productId` (cross-service)                                                     | 400         | `QualityErrorCodes.InvalidInputProduct` (`INVALID_INPUT_PRODUCT`) — existing      | `"Product {productId} does not exist or is inactive."`                                                                       |
| E2  | `POST` with non-existent `qualityTestId`                                                                 | 404         | `QualityErrorCodes.QtNotFound` (`QT_NOT_FOUND`) — existing                       | `"Quality test {qualityTestId} not found."`                                                                                  |
| E3  | `POST` with `qualityTestId` whose `Status != Active`                                                     | 409         | `QualityErrorCodes.QtNotActiveForRequirement` (`QT_NOT_ACTIVE_FOR_REQUIREMENT`) — **NEW** | `"Quality test {qualityTestId} is in status '{status}' and cannot be linked to a product. Only Active tests may be required."` |
| E4  | `POST` for `(productId, qualityTestId)` already linked with `IsActive = true`                            | 409         | `QualityErrorCodes.DuplicateProductTestRequirement` (`DUPLICATE_PRODUCT_TEST_REQUIREMENT`) — **NEW** | `"A requirement linking product {productId} to quality test {qualityTestId} already exists. Unlink first to change scope."`  |
| E5  | `POST` / `GET` with invalid `requiredOn` value                                                            | 400         | `QualityErrorCodes.InvalidQtRequirementScope` (`INVALID_QT_REQUIREMENT_SCOPE`) — **NEW** | `"requiredOn must be one of: GoodsReceipt, ProductionOutput, Both."`                                                          |
| E6  | `DELETE` with no matching active row                                                                     | 404         | `QualityErrorCodes.ProductTestRequirementNotFound` (`PRODUCT_TEST_REQUIREMENT_NOT_FOUND`) — **NEW** | `"No active requirement linking product {productId} to quality test {qualityTestId} was found."`                              |
| E7  | Caller lacks `quality-tests:update` (POST/DELETE) or `quality-tests:read` (GET)                          | 403         | `PERMISSION_DENIED` (existing)                                                   | Surfaced by `[RequirePermission]` infrastructure                                                                             |
| E8  | `POST` / `GET` with invalid route params (`productId <= 0`)                                              | 400         | FluentValidation `INVALID_INPUT_PRODUCT`                                         | per existing validator templates                                                                                             |
| E9  | `IInventoryClient.GetProductByIdAsync` returns `SERVICE_UNAVAILABLE` during `POST`                       | 503         | `CommonErrorCodes.ServiceUnavailable` (`SERVICE_UNAVAILABLE`) — existing         | `"Downstream service Inventory is unavailable. Please retry shortly."`                                                       |

**ProblemDetails mapping (per `CHG-ENH-005`):**

- `type` = `"https://warehouse.local/errors/{ERROR_CODE}"`
- `title` = machine code (SCREAMING_SNAKE_CASE)
- `detail` = developer English from the message column
- `extensions` populated where useful:
  - E1: `{ productId }`
  - E3: `{ qualityTestId, status }`
  - E4: `{ productId, qualityTestId, existingRequirementId }`
  - E6: `{ productId, qualityTestId }`

**Frontend i18n (`CHG-ENH-005` Group F):** New error codes `QT_NOT_ACTIVE_FOR_REQUIREMENT`, `DUPLICATE_PRODUCT_TEST_REQUIREMENT`, `INVALID_QT_REQUIREMENT_SCOPE`, `PRODUCT_TEST_REQUIREMENT_NOT_FOUND` MUST each have matching `errors.<CODE>` entries added to BOTH `frontend/src/shared/i18n/locales/en.ts` and `frontend/src/shared/i18n/locales/bg.ts` in the SAME PR. Suggested copy:

- en: `errors.QT_NOT_ACTIVE_FOR_REQUIREMENT = "The selected quality test is not active. Only active tests can be required for a product."`
- bg: `errors.QT_NOT_ACTIVE_FOR_REQUIREMENT = "Избраният качествен тест не е активен. Само активни тестове могат да бъдат изисквани за продукт."`
- en: `errors.DUPLICATE_PRODUCT_TEST_REQUIREMENT = "This quality test is already required for the selected product. Unlink first to change the scope."`
- bg: `errors.DUPLICATE_PRODUCT_TEST_REQUIREMENT = "Този качествен тест вече е изискван за избрания продукт. Първо премахнете връзката, за да промените обхвата."`
- en: `errors.INVALID_QT_REQUIREMENT_SCOPE = "The scope must be one of: Goods Receipt, Production Output, Both."`
- bg: `errors.INVALID_QT_REQUIREMENT_SCOPE = "Обхватът трябва да бъде един от: Получаване на стока, Производствен изход, И двете."`
- en: `errors.PRODUCT_TEST_REQUIREMENT_NOT_FOUND = "No active quality test requirement was found for this product and test."`
- bg: `errors.PRODUCT_TEST_REQUIREMENT_NOT_FOUND = "Не е намерено активно изискване за качествен тест за този продукт и тест."`

---

## 5. Versioning Notes

- **v1** — Initial change specification. Resolves `SDD-QUAL-001` OQ-3.

**Behavioral classification:** **BEHAVIORAL CHANGE — operator-visible.** Consumers no longer create `InspectionOrder` rows by default for products that have no requirement mapping. Operators MUST either:
1. Populate `ProductQualityTestRequirements` before the first inspection-triggering event after deployment (via `POST /api/v1/products/{productId}/quality-tests` per row), OR
2. Run the admin bulk endpoint `POST /api/v1/admin/quality-test-requirements/bulk` once with the desired `{ productIds, qualityTestIds, requiredOn }` set (idempotent — safe to re-run), OR
3. Accept that no inspection orders are created for any product until mapping rows are added.

**API version impact:** No version bump.

The three new endpoints are purely additive on `/api/v1/`. The consumer change is internal — no API contract on `POST /api/v1/inspection-orders` or `POST /api/v1/inspection-orders/{id}/start` is altered. The visible behavioral change is "fewer inspection orders are auto-created" — a tightening, not a loosening.

**Database migration required:** Yes.

- New migration `AddProductQualityTestRequirements` in `Warehouse.Quality.DBModel/Migrations/`.
- Creates `quality.ProductQualityTestRequirements` table per §1 schema.
- Adds the unique index `UQ_ProductQualityTestRequirements_Product_Test_Active` and the two non-unique indexes per §1.
- **No auto-seed in the migration.** The earlier sketch of a `Quality:SeedRequirementsFromExistingTests` feature flag that backfilled the table at migration-apply time was dropped in favor of the explicit admin bulk endpoint (`POST /api/v1/admin/quality-test-requirements/bulk`). Operators backfill explicitly after deploy. Rationale: keeping migrations free of cross-context data queries (`inventory.Products`) avoids accidental coupling at deploy time and gives operators visibility/control over which products opt in.

**Configuration changes:** None. (The previously-proposed `Quality:SeedRequirementsFromExistingTests` flag was dropped — see Database migration note above.)

**Backwards compatibility:** Behavioral tightening — see "Behavioral classification" above. JSON contracts on existing endpoints are unchanged. The change adds:
- One new table.
- Three new endpoints.
- Four new error codes (each with matching i18n entries in both locales).
- One new configuration key.
- One new service interface + implementation.
- Two consumer modifications (one query rewrite each).

---

## 6. Test Plan

### Unit Tests — ProductQualityTestRequirementService (`Warehouse.Quality.API.Tests/Unit/Services/`)

- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_ValidProductAndActiveTest_PersistsRow` — covers B5, returns 201, persisted row matches request, `CreatedAtUtc` populated.
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_ProductNotFound_ReturnsInvalidInputProduct` — `IInventoryClient` returns `Result.Failure(NotFound)`, service returns HTTP 400 `INVALID_INPUT_PRODUCT` (B3).
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_InventoryServiceUnavailable_ReturnsServiceUnavailable` — `IInventoryClient` returns `SERVICE_UNAVAILABLE`, service propagates 503 (E9).
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_QualityTestNotFound_ReturnsQtNotFound` — `qualityTestId` does not exist, service returns 404 `QT_NOT_FOUND` (B4).
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_DraftQualityTest_ReturnsQtNotActiveForRequirement` — `Status == Draft`, service returns 409 `QT_NOT_ACTIVE_FOR_REQUIREMENT` (B29, V5).
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_RetiredQualityTest_ReturnsQtNotActiveForRequirement` — `Status == Retired`, same code (B30).
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_DuplicateActivePair_ReturnsDuplicate` — pre-seeded active row, service returns 409 `DUPLICATE_PRODUCT_TEST_REQUIREMENT` (B6).
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_ReactivatesSoftDeletedRow` — pre-seeded row with `IsActive = false`, service re-activates in place (B7), returns 200 (not 201), `DeactivatedAtUtc` cleared, `IsActive = true`, `RequiredOn` updated.
- [ ] `[Unit] ProductQualityTestRequirementService_LinkAsync_PublishesQualityEvent` — verify `IPublishEndpoint.Publish<QualityEventOccurredEvent>` invoked with `EventType = ProductQualityTestRequirementLinked` (B8).
- [ ] `[Unit] ProductQualityTestRequirementService_UnlinkAsync_ActiveRow_SoftDeletes` — pre-seeded active row, service sets `IsActive = false`, `DeactivatedAtUtc` populated, no physical delete (B12).
- [ ] `[Unit] ProductQualityTestRequirementService_UnlinkAsync_NoMatchingRow_ReturnsNotFound` — no row exists, service returns 404 `PRODUCT_TEST_REQUIREMENT_NOT_FOUND` (B11).
- [ ] `[Unit] ProductQualityTestRequirementService_UnlinkAsync_AlreadyInactive_ReturnsNotFound` — pre-seeded `IsActive = false` row, service returns 404 (B11, B35).
- [ ] `[Unit] ProductQualityTestRequirementService_UnlinkAsync_PublishesQualityEvent` — verify `EventType = ProductQualityTestRequirementUnlinked` published (B13).
- [ ] `[Unit] ProductQualityTestRequirementService_ListAsync_NoRows_ReturnsEmpty` — empty product, returns 200 with empty array (B17, B21).
- [ ] `[Unit] ProductQualityTestRequirementService_ListAsync_DefaultExcludesInactive` — mixed active+inactive rows, default returns only active (B19).
- [ ] `[Unit] ProductQualityTestRequirementService_ListAsync_IncludeInactiveTrue_IncludesAll` — same fixture with `includeInactive=true`, returns both (B19).
- [ ] `[Unit] ProductQualityTestRequirementService_ListAsync_RequiredOnFilterMatchesBoth` — fixture has `RequiredOn = Both`, query with `requiredOn=GoodsReceipt` returns the `Both` row (B20).
- [ ] `[Unit] ProductQualityTestRequirementService_ListAsync_RequiredOnFilterExcludesNonMatching` — fixture has `RequiredOn = GoodsReceipt`, query with `requiredOn=ProductionOutput` excludes the row.

### Unit Tests — Consumer Behavior (`Warehouse.Quality.API.Tests/Unit/Consumers/`)

- [ ] `[Unit] GoodsReceiptCompletedEventConsumer_BuildInitialLines_NoRequirementsForProduct_OrderNotCreated` — inspectable receipt line for product with zero matching requirements, consumer logs Information and returns without creating `InspectionOrder` (B27).
- [ ] `[Unit] GoodsReceiptCompletedEventConsumer_BuildInitialLines_SomeLinesHaveRequirements_OrderCreatedWithMatched` — mixed receipt: line 1 has 2 matching requirements, line 2 has 0, order created with 2 inspection lines (B22, B25).
- [ ] `[Unit] GoodsReceiptCompletedEventConsumer_BuildInitialLines_BothScopeMatches_GoodsReceiptTrigger` — requirement with `RequiredOn = Both` is included in the goods-receipt consumer's matched set (B22).
- [ ] `[Unit] GoodsReceiptCompletedEventConsumer_BuildInitialLines_ProductionOutputScopeExcluded` — requirement with `RequiredOn = ProductionOutput` is excluded from the goods-receipt consumer (B22).
- [ ] `[Unit] GoodsReceiptCompletedEventConsumer_BuildInitialLines_InactiveRequirementExcluded` — requirement row with `IsActive = false` is excluded (V13).
- [ ] `[Unit] GoodsReceiptCompletedEventConsumer_BuildInitialLines_RetiredTestExcluded` — requirement points at `QualityTest` whose status changed to `Retired` after linking, consumer excludes the line per `qt.Status == Active` filter (B33 case 1).
- [ ] `[Unit] ProductionOutputEventConsumer_BuildInitialLines_NoRequirementsForProduct_OrderNotCreated` — produced product has zero matching requirements, no `InspectionOrder` created (B26).
- [ ] `[Unit] ProductionOutputEventConsumer_BuildInitialLines_MatchedRequirements_OrderCreated` — produced product has 3 matching requirements, order created with 3 inspection lines (B23, B24).
- [ ] `[Unit] ProductionOutputEventConsumer_BuildInitialLines_BothScopeMatches_ProductionOutputTrigger` — requirement with `RequiredOn = Both` is included in the production-output consumer's matched set (B23).
- [ ] `[Unit] ProductionOutputEventConsumer_BuildInitialLines_GoodsReceiptScopeExcluded` — requirement with `RequiredOn = GoodsReceipt` is excluded from the production-output consumer (B23).

### Unit Tests — FluentValidation (`Warehouse.Quality.API.Tests/Unit/Validators/`)

- [ ] `[Unit] LinkProductQualityTestRequestValidator_QualityTestIdZero_ReportsInvalid` — `qualityTestId = 0` flagged with `QT_NOT_FOUND`.
- [ ] `[Unit] LinkProductQualityTestRequestValidator_RequiredOnNullOrEmpty_ReportsInvalidScope` — empty `requiredOn`, validator surfaces `INVALID_QT_REQUIREMENT_SCOPE` (V3).
- [ ] `[Unit] LinkProductQualityTestRequestValidator_RequiredOnUnknownValue_ReportsInvalidScope` — `requiredOn = "Manual"` rejected (Q1 — Manual is intentionally out of scope) — V3, E5.
- [ ] `[Unit] LinkProductQualityTestRequestValidator_RequiredOnGoodsReceipt_Accepted` / `_ProductionOutput_Accepted` / `_Both_Accepted` — each valid value passes validation.

### Integration Tests — Quality.API Endpoints (`Warehouse.Quality.API.Tests/Integration/`)

- [ ] `[Integration] ProductQualityTestsController_LinkAsync_Valid_Returns201` — seeded product (mocked Inventory) + Active QualityTest, POST returns 201 with persisted DTO.
- [ ] `[Integration] ProductQualityTestsController_LinkAsync_ProductNotFound_Returns400` — Inventory mock returns 404, POST returns 400 `INVALID_INPUT_PRODUCT`.
- [ ] `[Integration] ProductQualityTestsController_LinkAsync_DraftTest_Returns409` — pre-seeded Draft test, POST returns 409 `QT_NOT_ACTIVE_FOR_REQUIREMENT`.
- [ ] `[Integration] ProductQualityTestsController_LinkAsync_DuplicateActive_Returns409` — pre-seeded active row, POST returns 409 `DUPLICATE_PRODUCT_TEST_REQUIREMENT`.
- [ ] `[Integration] ProductQualityTestsController_LinkAsync_RelinkSoftDeleted_Returns200` — pre-seeded inactive row, POST returns 200 (not 201), row re-activated (B7).
- [ ] `[Integration] ProductQualityTestsController_LinkAsync_WithoutUpdatePermission_Returns403` — caller without `quality-tests:update`, returns 403.
- [ ] `[Integration] ProductQualityTestsController_UnlinkAsync_Existing_Returns204` — pre-seeded active row, DELETE returns 204, row now `IsActive = false`.
- [ ] `[Integration] ProductQualityTestsController_UnlinkAsync_NoRow_Returns404` — no row, DELETE returns 404 `PRODUCT_TEST_REQUIREMENT_NOT_FOUND`.
- [ ] `[Integration] ProductQualityTestsController_UnlinkAsync_WithoutUpdatePermission_Returns403` — caller without `quality-tests:update`, returns 403.
- [ ] `[Integration] ProductQualityTestsController_ListAsync_DefaultExcludesInactive_Returns200` — mixed fixture, default response excludes `IsActive = false` rows.
- [ ] `[Integration] ProductQualityTestsController_ListAsync_IncludeInactiveTrue_Returns200WithAll` — same fixture with `?includeInactive=true`.
- [ ] `[Integration] ProductQualityTestsController_ListAsync_RequiredOnFilter_AppliedCorrectly` — fixture covering all three scopes, query with `requiredOn=GoodsReceipt` returns `GoodsReceipt` + `Both` rows.
- [ ] `[Integration] ProductQualityTestsController_ListAsync_UnknownProductId_Returns200WithEmpty` — `productId` that does not exist in Inventory still returns 200 with `[]` (B21).
- [ ] `[Integration] ProductQualityTestsController_ListAsync_WithoutReadPermission_Returns403` — caller without `quality-tests:read`, returns 403.

### Integration Tests — Consumer End-to-End (`Warehouse.Quality.API.Tests/Integration/Consumers/`)

- [ ] `[Integration] GoodsReceiptCompletedEventConsumer_ProductWithRequirements_CreatesInspectionOrder` — publish a `GoodsReceiptCompletedEvent` with one inspectable line; pre-seed two active requirements; assert one `InspectionOrder` is persisted with two inspection lines.
- [ ] `[Integration] GoodsReceiptCompletedEventConsumer_ProductWithoutRequirements_DoesNotCreateOrder` — publish event with inspectable line but no matching requirements; assert no `InspectionOrder` row exists; assert Information log was emitted (B27).
- [ ] `[Integration] ProductionOutputEventConsumer_ProductWithoutRequirements_DoesNotCreateOrder` — publish `ProductionOutputEvent`; pre-seeded product has `RequiresInspection = true` but no requirements; assert no `InspectionOrder`, no `QualityInspectionCreatedEvent` (B26).

### Migration / Seeding Tests (`Warehouse.Quality.API.Tests/Integration/Migrations/`)

- [ ] `[Integration] AddProductQualityTestRequirements_FreshDatabase_CreatesTableAndIndexes` — run migration on empty DB, assert table exists with the three indexes and column types per §1.
- [ ] `[Integration] AddProductQualityTestRequirements_SeedFlagFalse_NoSeedRows` — feature flag `false`, seed step skipped (zero rows post-migration).
- [ ] `[Integration] AddProductQualityTestRequirements_SeedFlagTrue_PopulatesCartesianForInspectableProducts` — feature flag `true`, pre-seeded `inventory.Products(RequiresInspection=1)` × `quality.QualityTests(Status=Active)`, seed populates the table with the expected row count.
- [ ] `[Integration] AddProductQualityTestRequirements_SeedFlagTrue_IsIdempotent` — flag `true`, table already has rows, seed step does NOT duplicate (B40 / migration idempotency).

---

## 7. Detailed Design

### 7.1 New EF Entity and Configuration

```csharp
// src/Databases/Warehouse.Quality.DBModel/Models/ProductQualityTestRequirement.cs
namespace Warehouse.Quality.DBModel.Models;

/// <summary>
/// Maps a Product (cross-context reference to Inventory.Products) to a QualityTest that
/// MUST be run when a GoodsReceipt or ProductionOutput event involves that product.
/// Soft-deactivation only; rows are never physically deleted.
/// Spec: CHG-FEAT-010.
/// </summary>
public sealed class ProductQualityTestRequirement
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int QualityTestId { get; set; }
    public QualityTestRequirementScope RequiredOn { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime? DeactivatedAtUtc { get; set; }
    public int? DeactivatedByUserId { get; set; }

    public QualityTest QualityTest { get; set; } = null!;
}

public enum QualityTestRequirementScope
{
    GoodsReceipt = 1,
    ProductionOutput = 2,
    Both = 3
}
```

Fluent API configuration:
```csharp
// src/Databases/Warehouse.Quality.DBModel/Configurations/ProductQualityTestRequirementConfiguration.cs
public sealed class ProductQualityTestRequirementConfiguration
    : IEntityTypeConfiguration<ProductQualityTestRequirement>
{
    public void Configure(EntityTypeBuilder<ProductQualityTestRequirement> builder)
    {
        builder.ToTable("ProductQualityTestRequirements", "quality");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityColumn();
        builder.Property(x => x.RequiredOn).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAtUtc).IsRequired().HasDefaultValueSql("SYSUTCDATETIME()");

        builder.HasOne(x => x.QualityTest)
            .WithMany()
            .HasForeignKey(x => x.QualityTestId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => new { x.ProductId, x.QualityTestId })
            .IsUnique()
            .HasDatabaseName("UQ_ProductQualityTestRequirements_Product_Test_Active");
        builder.HasIndex(x => x.ProductId)
            .HasDatabaseName("IX_ProductQualityTestRequirements_ProductId");
        builder.HasIndex(x => x.QualityTestId)
            .HasDatabaseName("IX_ProductQualityTestRequirements_QualityTestId");
    }
}
```

### 7.2 Consumer Predicate Sketch

`GoodsReceiptCompletedEventConsumer.BuildInitialLinesAsync` (replacing the existing `// TODO(OQ-3)` block):
```csharp
foreach (GoodsReceiptCompletedLine line in inspectableLines)
{
    List<int> matchedTestIds = await _db.ProductQualityTestRequirements
        .Where(r => r.ProductId == line.ProductId
            && r.IsActive
            && (r.RequiredOn == QualityTestRequirementScope.GoodsReceipt
                || r.RequiredOn == QualityTestRequirementScope.Both)
            && r.QualityTest.Status == QualityTestStatus.Active)
        .Select(r => r.QualityTestId)
        .ToListAsync(cancellationToken)
        .ConfigureAwait(false);

    foreach (int testId in matchedTestIds)
    {
        initial.Add(new AddInspectionLineRequest
        {
            QualityTestId = testId,
            ProductId = line.ProductId,
            BatchId = null,
            LocationId = locationId,
            SampledQuantity = 0m,
            Notes = $"Receipt line {line.GoodsReceiptLineId}"
        });
    }
}

if (initial.Count == 0)
{
    _logger.LogInformation(
        "No quality test requirements configured for any inspectable line on GoodsReceipt {GoodsReceiptNumber}; skipping inspection order.",
        evt.GoodsReceiptNumber);
    return Array.Empty<AddInspectionLineRequest>();
}
```

The consumer's `Consume` method MUST be adjusted to short-circuit BEFORE invoking `_orderService.CreateFromConsumerAsync` when `initial.Count == 0` (B27).

### 7.3 New Endpoints — Route Sketch

| Verb   | Route                                                              | Permission             | Body / Query                                       | Returns                                                                |
| ------ | ------------------------------------------------------------------ | ---------------------- | -------------------------------------------------- | ---------------------------------------------------------------------- |
| POST   | `/api/v1/products/{productId}/quality-tests`                       | `quality-tests:update` | `{ qualityTestId, requiredOn }`                    | `201 Created` (or `200 OK` on re-activation) + `ProductQualityTestRequirementDto` |
| DELETE | `/api/v1/products/{productId}/quality-tests/{qualityTestId}`       | `quality-tests:update` | n/a                                                | `204 No Content`                                                       |
| GET    | `/api/v1/products/{productId}/quality-tests`                       | `quality-tests:read`   | `?includeInactive=<bool>&requiredOn=<scope>`       | `200 OK` + `ProductQualityTestRequirementDto[]`                        |
| POST   | `/api/v1/admin/quality-test-requirements/bulk`                     | `quality-tests:update` | `{ productIds[], qualityTestIds[], requiredOn }`   | `200 OK` + `{ inserted, skipped, reactivated }`. Idempotent — re-running with the same payload returns `inserted = 0`. Non-Active test ids are silently skipped (counted in `skipped`). Used by operators to backfill the table after deploy. |

### 7.4 Error Code Constant Additions

`src/Warehouse.Common/ErrorCodes/QualityErrorCodes.cs`:
```csharp
public const string ProductTestRequirementNotFound = "PRODUCT_TEST_REQUIREMENT_NOT_FOUND";
public const string DuplicateProductTestRequirement = "DUPLICATE_PRODUCT_TEST_REQUIREMENT";
public const string QtNotActiveForRequirement = "QT_NOT_ACTIVE_FOR_REQUIREMENT";
public const string InvalidQtRequirementScope = "INVALID_QT_REQUIREMENT_SCOPE";
```

### 7.5 Affected System Specs (Phase 2 reflective updates — NOT part of this spec)

| Spec ID                  | Update Type            | Change                                                                                                                                                                                                                                                                  |
| ------------------------ | ---------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `SDD-QUAL-001` §2.2.4    | Authoritative rewrite  | Replace the "all currently-Active QualityTest" Cartesian default in the consumer flow with the per-product requirement query. Add a MUST rule: consumers MUST NOT create an `InspectionOrder` when no matching requirements exist for any inspectable line. Reference `CHG-FEAT-010`. |
| `SDD-QUAL-001` §7.1      | Authoritative addition | Add the three new endpoints (`POST`, `DELETE`, `GET` under `/api/v1/products/{productId}/quality-tests`) with their permissions.                                                                                                                                       |
| `SDD-QUAL-001` §7.2      | Authoritative addition | Add the `quality.ProductQualityTestRequirements` table to the schema sketch (columns, types, indexes per §1 of this CHG).                                                                                                                                              |
| `SDD-QUAL-001` §8        | Reflective             | Add the new `Quality:SeedRequirementsFromExistingTests` configuration key.                                                                                                                                                                                             |
| `SDD-QUAL-001` OQ-3      | Reflective             | Mark OQ-3 as **RESOLVED by CHG-FEAT-010 (2026-05-26)**. Brief summary: per-product mapping landed; consumer queries `ProductQualityTestRequirements` joined to `QualityTests` filtering by `IsActive`, scope, and `Status = Active`.                                                  |
| `SDD-QUAL-001` §2.6      | Reflective             | Add two new event types (`ProductQualityTestRequirementLinked`, `ProductQualityTestRequirementUnlinked`) to the `QualityEvent.EventType` enumeration.                                                                                                                                          |
| `cross-reference-map.md` | Authoritative addition | New `CHG-FEAT-010` section enumerating affected source files (new entity, configuration, service, controller, error codes, consumer modifications, migration, i18n locales).                                                                                            |

---

## 8. Migration Plan

1. **Pre-deployment (every environment):**
   - Decide whether to backfill: review the existing `QualityTest` catalogue (count of `Active` rows) and the count of `Product`s with `RequiresInspection = true`. The Cartesian product is the seed size — confirm it is operationally acceptable (typically < 10000 rows for mid-size deployments). If the catalogue contains tests that genuinely apply to ALL inspectable products, set `Quality:SeedRequirementsFromExistingTests = true` in `appsettings.json` BEFORE the deployment. Otherwise, leave the flag at default (`false`) and plan to populate the table via the API (Postman / scripts) immediately after deployment.
   - Brief Quality / Operations team on the behavioral change: products with no requirements will produce no inspection orders post-deployment.
2. **Deployment:**
   - Ship Quality.API with the new entity, controller, service, migration, and consumer modifications in a single PR. The migration is applied automatically on startup per `Program.cs` migrate-on-start (existing pattern). Frontend i18n entries for the four new error codes ship in the same PR.
   - Verify the migration's seed step ran (or did not run) by checking the row count immediately post-migration. The migration logs a `Information` line: `"AddProductQualityTestRequirements seed step: <rows> rows inserted (flag = <true|false>)."`.
3. **Post-deployment (48h monitoring):**
   - Track the count of `InspectionOrder` rows created per hour vs the pre-deployment baseline. A drop is expected (the Cartesian default is gone); a sustained drop to zero indicates the requirement table is empty / mis-populated.
   - Monitor the new Information log signature `"No quality test requirements configured for ..."` — a non-zero rate is fine and expected for products without mappings; a sustained high rate signals that operators have not yet populated the table.
   - Monitor 4xx / 5xx on the three new endpoints. `409 DUPLICATE_PRODUCT_TEST_REQUIREMENT` and `404 PRODUCT_TEST_REQUIREMENT_NOT_FOUND` are operator-visible "expected" errors; `503 SERVICE_UNAVAILABLE` from Inventory during `POST` should remain near zero (existing dependency).
4. **Rollback:**
   - Revert Quality.API to the previous image. The consumer reverts to the "all-Active" Cartesian default. The `ProductQualityTestRequirements` table remains (orphan but harmless — no FK from any other table). The three new endpoints become 404. Frontend i18n entries can stay. **No data loss.**
   - If a forward-rollback is required (e.g., seed step produced an unwanted Cartesian on an environment where it should not have run), DELETE the seeded rows via `DELETE FROM quality.ProductQualityTestRequirements WHERE CreatedByUserId = 0` (the seed step uses `CreatedByUserId = 0` to tag seed rows) — documented in §1.

---

## 9. Open Questions

- [ ] **Q1.** Should `RequiredOn` include a `Manual` value (matched on operator-driven `POST /api/v1/inspection-orders` with `TriggerSource = Manual`), or is "Manual" by definition operator's choice and the requirement table should be silent on manual flows? **Recommendation: silent.** Manual inspection orders are by their nature freeform — the operator explicitly picks the inspection lines from the SPA, and constraining that choice would be a UX regression. The requirement table only constrains consumer-driven orders. If a future CHG introduces "suggested tests when creating a manual order", the suggestion source SHOULD be the same `ProductQualityTestRequirements` table queried with `RequiredOn IN (GoodsReceipt, ProductionOutput, Both)`, not a new `Manual` scope. **Locked as v1 design: enum has three values, `Manual` is excluded.**

- [ ] **Q2.** Should the `Quality:SeedRequirementsFromExistingTests` flag remain available after the initial deployment, or be deprecated after one use? **Recommendation: deprecate-and-remove in the NEXT change spec.** The flag is a one-shot migration assistant — after the initial backfill (and after operators have iterated on the requirement table), re-running the seed would either be a no-op (idempotency check) or risk re-introducing Cartesian rows that operators had previously cleaned up. A follow-up CHG that touches Quality migrations SHOULD remove the flag and the seed step after one to two release cycles. Tracked here, not blocking v1.

---
