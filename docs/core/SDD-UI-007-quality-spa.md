# SDD-UI-007 — Quality Operations SPA

> Status: Implemented
> Last updated: 2026-12-30
> Owner: TBD
> Category: Core
> Source of truth: Reflective (this spec describes the SPA module as implemented; the backend authority is `SDD-QUAL-001`)

## 1. Context & Scope

This spec defines the Vue 3 / TypeScript SPA module for the Quality Operations domain. It provides a web-based interface for managing quality test definitions, inspection orders (including test execution recording), quality holds, and the read-only quality event history. The SPA consumes the `Warehouse.Quality.API` REST endpoints defined in `SDD-QUAL-001` via the YARP gateway routes `/api/v1/quality-tests`, `/api/v1/inspection-orders`, `/api/v1/quality-holds`, `/api/v1/quality-events`, and `/api/v1/products/{productId}/quality-tests`.

**ISA-95 Conformance:** This UI module supports the ISA-95 Part 3 §6.6 Quality Test Execution Management activity model. It enables operators to create and version quality test definitions (ISA-95 Quality Test Definition), trigger and execute inspection orders (Quality Test Request + Quality Test Result), place advisory quality holds on material lots (Part 2 §7 Material Status Management), and review the immutable operations-event log per ISA-95 Rule 10.

### In scope (v1)

- **Quality Tests:** list (paginated, filtered), create (kind-aware acceptance-criteria sub-form for Numeric / Boolean / Visual), detail view, edit (Draft only), activate (Draft → Active), retire (Draft/Active → Retired), spawn new draft version (Active → new Draft)
- **Inspection Orders:** list (paginated, filtered), create (manual with header + line builder), detail view (header card + lines table with kind-aware per-line "Record Execution" action), status transitions: Start (Draft → InProgress), Complete (InProgress → Completed), Close (Completed → Closed), Cancel (Draft/InProgress → Cancelled, disabled when any execution exists)
- **Test Executions:** kind-aware record-execution form (Numeric input, Boolean radio, Visual pass/fail + optional Inconclusive override with required notes), append-only — UI shows only the latest per line
- **Quality Holds:** list (paginated, filtered, status toggle Active/Released), place (product + batch + warehouse + optional location + reason), release (with optional release reason), detail view with advisory-only notice
- **Quality Events:** read-only paginated table with column filters and expandable JSON payload viewer
- **Product Required Tests:** a "Required Tests" tab on the product page to list, add and remove the quality tests a product requires, each with a scope
- **Sidebar navigation group:** "Quality" group with Tests / Inspections / Holds / Events
- **Form display mode** (modal vs page) per `SDD-UI-002` for every CRUD form organism
- **Internationalization** (English and Bulgarian) — every label key exists in both `en.ts` and `bg.ts`
- **Density-aware** Vuetify components everywhere
- **Back navigation** via the shared `useGoBack` composable
- **API error mapping** via the shared `getApiErrorMessage(err, t)` helper that surfaces backend ProblemDetails error codes as localized strings

### Out of scope (deferred)

- **Hold consumer-side enforcement** — Quality v1 publishes hold events; the UI accordingly displays a banner explaining the advisory-only nature of holds. The actual blocking behavior in Inventory/Fulfillment is a separate CHG (per `SDD-QUAL-001` Out-of-Scope #1).
- **Inspection-order edit page** — header edits are out of scope for v1 since the only mutable field is `notes`. A future change may expose this.
- **Permission-driven hiding** is wired through the shared `usePermissions` composable for the create/place actions; finer-grained per-button RBAC will follow once the permissions composable matures across the codebase.
- **Statistical sampling, RMA workflow, NCR entity, calibration, rework, certificates** — all out of scope of `SDD-QUAL-001` itself.

### Related specs

- `SDD-QUAL-001` — Backend Quality API (authoritative source; all endpoints consumed by this module)
- `SDD-UI-001` — Auth Administration SPA (base architecture, shared components, layout, density, i18n)
- `SDD-UI-002` — Form Display Mode (modal vs page rendering for CRUD forms)
- `SDD-UI-005` — Fulfillment SPA (structural template followed by this module)
- `SDD-UI-006` — Production SPA (most recent precedent; this module mirrors its file/composable layout exactly)
- `SDD-AUTH-001` — JWT authentication and `quality-*` permission set
- `SDD-INV-001` — Products referenced by inspection lines and holds (product selector via shared inventory composables)
- `SDD-INV-002` — Batches referenced by inspection lines and holds (batch selector filtered by selected product)
- `SDD-INV-003` — Warehouses and storage locations referenced by inspection orders and holds
- `CHG-FEAT-010` — Per-product quality test requirements (endpoints consumed by the Required Tests tab)
- `CHG-ENH-005` — Error code constants — every `errors.QUAL_*` key from the backend `QualityErrorCodes.cs` has a matching entry in both locale files
- `CHG-ENH-006` — Correlation-ID propagation on the shared Axios client (automatic for this module)
- `CHG-REFAC-012` — Navigation strategy + search params composables (used selectively where they add value)

---

## 2. Behavior

### 2.1 Sidebar Navigation

- The sidebar MUST include a "Quality" navigation group below the Production group and above the Inventory Operations group.
- The group MUST contain the following navigation items, each with an icon and translated label:
  - Quality Tests (`mdi-clipboard-check`)
  - Inspection Orders (`mdi-clipboard-list`)
  - Quality Holds (`mdi-lock-alert`)
  - Quality Events (`mdi-history`)
- The active navigation item MUST be visually highlighted based on the current route.
- The group MUST be collapsible (matching existing sidebar group behavior), and have a rail-mode collapsed variant.

### 2.2 Quality Tests

#### 2.2.1 Quality Tests List (`/quality/tests`)

- Server-paginated `v-data-table-server` with column filters for code, name, measurement kind, and status (per the project's `useColumnFilters` composable).
- Default sort: code ascending (matches backend default).
- Status column renders a colored chip: `Draft` grey, `Active` green, `Retired` red. Measurement kind renders a colored chip: Numeric blue, Boolean purple, Visual amber.
- Action chips per row, status-gated:
  - All statuses: View (detail link)
  - `Draft`: Edit, Activate, Retire
  - `Active`: Retire, New Version
  - `Retired`: (view only)
- A "Create Quality Test" button respects `formDisplayMode`: in modal mode it opens `QualityTestFormDialog`; in page mode it routes to `/quality/tests/create`.

#### 2.2.2 Quality Test Detail (`/quality/tests/:id`)

- Header section with code, version, name, measurement kind chip, status chip, and the same action buttons as the listing row.
- Information card with code, version, name, measurement kind, unit of measure, created/activated/retired timestamps, description.
- Acceptance-criteria card displaying the JSON payload as a formatted code block.
- Back button calls `useGoBack().goBack({ name: 'quality-tests-list' })`.

#### 2.2.3 Create / Edit Quality Test

The form organism `QualityTestFormDialog.vue` accepts a `mode: 'dialog' | 'page'` prop.

- Header fields: Code (optional, alphanumeric + hyphens up to 40 chars), Name (1–200 chars, required), Description (≤2000 chars), Measurement Kind (Numeric/Boolean/Visual — readonly after create), Unit of Measure (Numeric only, ≤20 chars).
- **Kind-aware acceptance-criteria sub-form:**
  - **Numeric:** Min, Target, Max, Decimal Places. Live cross-field validation: at least one of Min/Max, Min ≤ Max, Target within [Min, Max] when set.
  - **Boolean:** Expected Value radio (true/false), optional Display Label.
  - **Visual:** info banner only (the criteria payload is `{}` per spec).
- Changing measurement kind in create mode resets the kind-specific sub-form. In edit mode, measurement kind is read-only.
- Submit calls `POST /api/v1/quality-tests` (create) or `PUT /api/v1/quality-tests/{id}` (edit). On success, success toast + close + emit `saved`.

### 2.3 Inspection Orders

#### 2.3.1 Inspection Orders List (`/quality/inspections`)

- Server-paginated table with column filters for inspection-order number, status, trigger source, and warehouse.
- Default sort: created date descending.
- Status chip colors: Draft grey, InProgress amber, Completed green, Closed teal-darken-2, Cancelled red. Result chip colors: Passed green, Failed red, Inconclusive amber-darken-2.
- Action chips per row, status-gated:
  - All statuses: View
  - `Draft`: Start, Cancel
  - `InProgress`: Complete, Cancel (disabled if any execution exists)
  - `Completed`: Close
- Create button respects `formDisplayMode`.

#### 2.3.2 Inspection Order Detail (`/quality/inspections/:id`)

- Header: inspection-order number, trigger source label and source-reference (when present), status chip, result chip (when present), action buttons gated on status.
- Cancel button is rendered but `disabled` when not allowed (InProgress + already-recorded executions).
- Information card: warehouse (name resolved via Inventory lookup), created/started/completed/closed/cancelled timestamps, notes.
- Lines table: quality-test code/name, measurement-kind chip, product (name resolved via Inventory lookup), batch, sampled quantity, latest-execution outcome chip, action column.
- Per-line "Record Execution" button (visible only on `InProgress` orders) opens `RecordExecutionFormDialog`.
- Per-line delete button (visible only on `Draft` orders) removes the line.

#### 2.3.3 Create Inspection Order

The form organism `InspectionOrderFormDialog.vue` accepts `mode: 'dialog' | 'page'`.

- Header: Trigger Source (Manual/GoodsReceipt/ProductionOutput), Warehouse, conditional Source-Reference Type + ID (when trigger is not Manual), Notes.
- Lines builder: in-memory list with an "Add Line" button that opens the inner `InspectionLineFormDialog.vue` to assemble one `AddInspectionLineRequest` at a time. The inner dialog uses the cached active Quality Test list from the Pinia store, plus product and batch selectors (batch filtered by selected product).
- Submit calls `POST /api/v1/inspection-orders` with the assembled lines in a single payload.

#### 2.3.4 Record Test Execution

The `RecordExecutionFormDialog.vue` is opened from the inspection-order detail per line. It is kind-aware:

- **Numeric:** numeric value input (required).
- **Boolean:** radio (True/False).
- **Visual:** Pass/Fail radio + optional "Mark as Inconclusive" checkbox; when Inconclusive is checked the Notes field validates as required (per spec V30, error code `INCONCLUSIVE_REQUIRES_NOTES`).
- The Notes field always accepts ≤2000 chars.
- Submit calls `POST /api/v1/inspection-orders/{orderId}/lines/{lineId}/executions`. Backend auto-evaluation determines the `Outcome` (Passed/Failed/Inconclusive); the UI displays it after reload.

### 2.4 Quality Holds

#### 2.4.1 Quality Holds List (`/quality/holds`)

- Server-paginated table with column filters for product name, batch number, warehouse, status, reason.
- Default sort: placed-at descending. Default status filter: `Active`.
- A `v-btn-toggle` above the table switches the status filter between Active / Released / All.
- Status chip colors: Active red, Released green.
- Action chips per row, status-gated:
  - All statuses: View
  - `Active`: Release (opens `ReleaseHoldFormDialog`)
- Create ("Place Hold") button respects `formDisplayMode`.

#### 2.4.2 Quality Hold Detail (`/quality/holds/:id`)

- Header with hold ID and short reason summary, status chip, Release button when Active.
- Advisory-only banner displayed at the top when the hold is `Active` (per `SDD-QUAL-001` §2.4.4 — events publish but downstream consumers do not yet enforce blocking).
- Information card: product (resolved name), batch, warehouse (resolved name), location ID, placed-at timestamp, optional inspection-order link, released-at timestamp (when released), reason, release-reason (when released), notes.

#### 2.4.3 Place Hold

The `QualityHoldFormDialog.vue` accepts `mode: 'dialog' | 'page'`.

- Fields: Product (autocomplete from inventory), Batch (autocomplete filtered by product), Warehouse, Location (autocomplete filtered by warehouse, optional), Reason (required, 1–200 chars, counter), Inspection Order ID (optional integer), Notes (≤2000 chars).
- An info banner at the top of the form reiterates the v1 advisory-only behavior.
- Submit calls `POST /api/v1/quality-holds`.

#### 2.4.4 Release Hold

`ReleaseHoldFormDialog.vue` (used from both list and detail) shows an explanation, an optional release-reason textarea (≤500 chars), and emits the reason on confirm. The parent composable forwards it to `POST /api/v1/quality-holds/{id}/release`.

### 2.5 Quality Events (`/quality/events`)

- Read-only paginated table with column filters for event type, entity type, inspection-order number, quality-test code, and correlation ID.
- Default sort: occurred-at descending.
- Each row is expandable to show the correlation ID and the formatted JSON payload (re-pretty-printed via `JSON.stringify(JSON.parse(payload), null, 2)` with a try/catch fallback).
- No row-level write actions.

### 2.6 Product Required Tests Tab (`/products/:id`)

- The product page MUST show two tabs under its header: "Product Information" (default; the information, BOM, accessories and substitutes cards) and "Required Tests". The quick-look product dialog of the product list does not show required tests.
- The product page MUST NOT wait for the required-tests list: the header and the first tab show once Inventory has answered.
- The "Required Tests" tab MUST list the product's active requirements from `GET /api/v1/products/{productId}/quality-tests`, each with quality-test code, name and scope, in the order the API returns them. While the list loads it MUST show a progress indicator. The empty-state text MUST show only after a successful load that returned none.
- When a load of the list fails, the tab MUST say that the list could not be loaded and offer "Try again". Rows already shown MUST stay.
- Only the answer to the latest list request MUST be applied.
- "Add Test" MUST be disabled while the list is loading or its last load failed.
- "Add Test" MUST open a dialog (in both form display modes, like the page's other add dialogs) with two required fields, neither preselected: Quality Test and Applies To (Goods receipts = `GoodsReceipt`, Production outputs = `ProductionOutput`, Both = `Both`).
- Opening the dialog MUST reload the list; the Quality Test field MUST be disabled while the list loads.
- The Quality Test field MUST offer only `Active` tests not already listed for the product (a test already selected stays shown), labelled with code, version and name.
- Save MUST call `POST /api/v1/products/{productId}/quality-tests` with `{ qualityTestId, requiredOn }`, MUST be disabled while the call runs, and MUST reload the list afterwards, also when the call fails; after a failure the dialog stays open. The dialog MUST NOT be closable while the call runs.
- Each row MUST have a remove button that calls `DELETE /api/v1/products/{productId}/quality-tests/{qualityTestId}`, without a confirmation, like the page's other lists. A removed row MUST leave the list when the call succeeds, and the list MUST be reloaded after success and after failure.
- The scope of a listed test is not editable in place; it is changed by removing the test and adding it again (`CHG-FEAT-010` B6).
- Errors MUST be shown through `getApiErrorMessage(err, t)`, at most one message per click: the reload that follows a failed add or remove, or that runs when the dialog opens, reports its failure only in the tab. The tab does not hide actions by permission; the API enforces `quality-tests:read` / `quality-tests:update`.

---

## 3. Cross-Cutting Compliance (per `CLAUDE.md` §0.3 B)

### 3.1 i18n parity (both locales)

Every translation key under `quality.tests`, `quality.inspections`, `quality.executions`, `quality.holds`, `quality.events`, plus the new `nav.quality*`, `nav.qualityTests`, `nav.inspectionOrders`, `nav.qualityHolds`, `nav.qualityEvents`, and `pageTitle.{createQualityTest,editQualityTest,qualityTestDetail,createInspectionOrder,inspectionOrderDetail,createQualityHold,qualityHoldDetail}` entries MUST exist in BOTH `frontend/src/shared/i18n/locales/en.ts` and `bg.ts`. Adding or renaming a key requires updating both files in the same PR. Every backend error code in `Warehouse.Common/ErrorCodes/QualityErrorCodes.cs` MUST have a matching `errors.<CODE>` key in both locales (Phase 2 work; verified at this layer to render correctly via `getApiErrorMessage`).

### 3.2 Density

Every Vuetify `v-data-table-server`, `v-table`, `v-card`, `v-text-field`, `v-select`, `v-autocomplete`, `v-textarea`, `v-radio-group`, `v-checkbox`, `v-list` in this module MUST bind `:density="vm.layout.vuetifyDensity"` (or `:density="layout.vuetifyDensity"` in form organisms). Spacing classes derive from `vm.layout.isCompact ? 'mb-2 pa-3' : 'mb-4 pa-4'`. The `density="compact"` literal is forbidden except inside Vuetify `v-alert` accents where the literal is intentional.

### 3.3 Form display mode (modal vs page)

Every CRUD form organism in this module accepts a `mode: 'dialog' | 'page'` prop. Listings dispatch via `useLayoutStore().isPageMode` to either `router.push` the dedicated create/edit route OR open the `*FormDialog`. Page-mode wrapper components embed the same organism via the shared `FormWrapper.vue` molecule with a Back button calling `useGoBack().goBack({ name: '<listing>' })`.

Form-page route names registered with `DefaultLayout.vue` `formPageRoutes`: `quality-test-create`, `quality-test-edit`, `inspection-order-create`, `quality-hold-create`.

### 3.4 Back navigation

All detail and create/edit page goBack implementations call the shared `useGoBack` composable. Hard-coded `router.push({ name: '<listing>' })` calls are limited to the fallback parameter passed to `useGoBack().goBack(fallback)`.

### 3.5 API error mapping

Every `catch (err)` block in this module's composables calls `notification.error(getApiErrorMessage(err, t))`. The helper maps backend `title` (machine code) to `errors.<CODE>` localized strings; if a key is missing it falls back to `data.detail` (developer English) — flagged for review when seen in QA.

### 3.6 Correlation ID

The module uses the shared Axios instance (`@shared/api/client`) for all API traffic. The shared client's request interceptor attaches `X-Correlation-ID` automatically. No module-specific correlation work was required.

### 3.7 Shared HTTP client and createCrudApi

All four API surfaces (`qualityTests`, `inspectionOrders`, `qualityHolds`, `qualityEvents`) use `createCrudApi(...)` from `@shared/api/createCrudApi.ts` for the standard CRUD methods and `apiClient.post(...)` directly for the status-transition / sub-resource calls. No bare `axios.create()` or `fetch()` is used.

---

## 4. Module Layout

```
frontend/src/features/quality/
├── api/
│   ├── inspectionOrders.ts        # createCrudApi + start/complete/close/cancel + line CRUD + recordExecution
│   ├── qualityEvents.ts           # createCrudApi (search only)
│   ├── qualityHolds.ts            # createCrudApi + releaseQualityHold
│   └── qualityTests.ts            # createCrudApi + activate/retire/newVersion + product requirement list/link/unlink
├── components/organisms/
│   ├── InspectionLineFormDialog.vue
│   ├── InspectionOrderDetail.vue
│   ├── InspectionOrderFormDialog.vue
│   ├── InspectionOrdersList.vue
│   ├── QualityEventsList.vue
│   ├── QualityHoldDetail.vue
│   ├── QualityHoldFormDialog.vue
│   ├── QualityHoldsList.vue
│   ├── QualityTestDetail.vue
│   ├── QualityTestFormDialog.vue
│   ├── QualityTestsList.vue
│   ├── RecordExecutionFormDialog.vue
│   └── ReleaseHoldFormDialog.vue
├── composables/
│   ├── useInspectionOrderDetailView.ts
│   ├── useInspectionOrdersView.ts
│   ├── useQualityEventsView.ts
│   ├── useQualityHoldDetailView.ts
│   ├── useQualityHoldsView.ts
│   ├── useQualityTestDetailView.ts
│   └── useQualityTestsView.ts
├── store.ts                       # Pinia — caches active QualityTest list (60s TTL) for line dropdowns
├── types/quality.ts               # all DTOs + request types + string-union enums
└── views/
    ├── inspection-orders/
    │   ├── InspectionOrderCreatePage.vue
    │   ├── InspectionOrderDetailView.vue
    │   └── InspectionOrdersView.vue
    ├── quality-events/
    │   └── QualityEventsView.vue
    ├── quality-holds/
    │   ├── QualityHoldCreatePage.vue
    │   ├── QualityHoldDetailView.vue
    │   └── QualityHoldsView.vue
    └── quality-tests/
        ├── QualityTestCreatePage.vue
        ├── QualityTestDetailView.vue
        ├── QualityTestEditPage.vue
        └── QualityTestsView.vue
```

Routes are registered in `frontend/src/app/router/quality.routes.ts` and composed into the main router in `frontend/src/app/router/index.ts`.

---

## 5. Routes

| Route | Name | Component |
|---|---|---|
| `/quality/tests` | `quality-tests-list` | `QualityTestsView.vue` |
| `/quality/tests/create` | `quality-test-create` | `QualityTestCreatePage.vue` |
| `/quality/tests/:id` | `quality-test-detail` | `QualityTestDetailView.vue` |
| `/quality/tests/:id/edit` | `quality-test-edit` | `QualityTestEditPage.vue` |
| `/quality/inspections` | `inspection-orders-list` | `InspectionOrdersView.vue` |
| `/quality/inspections/create` | `inspection-order-create` | `InspectionOrderCreatePage.vue` |
| `/quality/inspections/:id` | `inspection-order-detail` | `InspectionOrderDetailView.vue` |
| `/quality/holds` | `quality-holds-list` | `QualityHoldsView.vue` |
| `/quality/holds/create` | `quality-hold-create` | `QualityHoldCreatePage.vue` |
| `/quality/holds/:id` | `quality-hold-detail` | `QualityHoldDetailView.vue` |
| `/quality/events` | `quality-events-list` | `QualityEventsView.vue` |

All routes inherit `meta: { requiresAuth: true }` from the parent `DefaultLayout.vue` route record and include a `titleKey` + `icon` for the app-bar title and tab icon.

---

## 6. Versioning Notes

- **v1 — Initial implementation (2026-05-23)**
  - Full SPA module covering CRUD + status transitions + execution recording + holds for the `SDD-QUAL-001` backend.
  - Kind-aware Quality-Test form (Numeric/Boolean/Visual acceptance criteria).
  - Kind-aware Test-Execution form with Visual-only Inconclusive override.
  - Status-toggle filter on Quality Holds list (Active/Released/All).
  - Advisory-only banner on active holds + on the place-hold form, per `SDD-QUAL-001` §2.4.4.
  - Sidebar group with rail-mode collapsed variant.
  - Both locales (en/bg) updated in the same change set.
  - **Non-breaking** — new SPA module, no removed routes.
- **v1.1 (2026-12-30)** — "Required Tests" tab on the product page (§2.6), the UI deferred by CHG-FEAT-010. Non-breaking.

Any future change that renames a route, removes a status transition button, or changes the kind-aware form layout is a breaking change to this spec and MUST bump to `v2`.

---

## 7. Test Plan

Frontend test infrastructure (Vitest) is not yet established for the existing SPA modules; see `SDD-UI-005` / `SDD-UI-006` for the same posture. v1 verification is performed via:

- Build verification: `npm run build` MUST succeed with 0 errors (verified at implementation time).
- Manual / Chrome DevTools MCP verification per Phase 7 (`ui-validate`):
  - Sidebar shows the Quality group with four items (compact + comfortable density).
  - Quality Tests CRUD: create Numeric / Boolean / Visual tests; activate, retire, new-version transitions.
  - Inspection Orders: create with lines; start → record executions → complete; verify result chip; verify Cancel button disabled when executions exist.
  - Quality Holds: place + release; verify advisory banner; verify status toggle filter.
  - Product page: add a required test with each scope, remove it, verify the list and both locales; a slow list load; a failed load and "Try again"; a change by another user before an add and before a remove.
  - Quality Events: filter by event type and correlation ID; verify expand-row JSON payload.
  - Both locales render fully — no raw `t('quality.…')` paths visible.
  - Density toggle and form-display-mode toggle propagate to all Quality views.
  - Correlation ID present on every `XHR` request to `/api/v1/quality-*`.
  - Error responses surfaced through `getApiErrorMessage` render localized error strings.

Future enhancement: add Vitest for component-level testing across the SPA (tracked separately from this spec).
