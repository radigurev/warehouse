# Warehouse — Project Instructions

> Last updated: 2026-05-26
>
> This file is the always-loaded entry point. It contains only the rules that apply to EVERY task.
> Bulky reference material lives in `.claude/context/*.md` and is read on demand — see §0.4 below for the index.

---

## 0. Execution Pipeline (summary)

```
1. spec-writer
2. implement          (backend C#)
3. test               (backend tests)
4. validate           (spec ↔ code ↔ tests)
5. isa95-validate
6. implement-frontend   ┐ only when the work touches the SPA
7. ui-validate          ┘ (Chrome DevTools MCP)
```

| Phase | Agent | Persona / Reference | Purpose |
|---|---|---|---|
| 1. Spec Writer | `spec-writer` (global) | `doc-governance.md` + `spec-writer.md` | Write/update the SDD before code |
| 2. Backend Implementator | `implement` (global) | `csharp-persona.md` + `persona-dotnet8-microservices.md` (+ `persona-database.md` for DB) | Write production C# code |
| 3. Tester | `test` (global) | `csharp-persona.md` + `tester-base.md` (+ `tester-ef-orm.md` / `tester-integration.md`) | Write NUnit tests |
| 4. Spec Validator | `validate` (global) | `doc-governance.md` + `spec-validator.md` | Validate spec ↔ code ↔ tests |
| 5. ISA-95 Validator | `isa95-validate` (project) | `.claude/agents/isa95-validate.md` + `.claude/context/isa95.md` | Validate standard alignment |
| 6. Frontend Implementator | `implement-frontend` (global) | reads project `CLAUDE.md` §0.3 (B) | Write Vue 3 / TS code |
| 7. UI Validator | `ui-validate` (global) | Chrome DevTools MCP | Drive the running SPA and verify the feature works (i18n, density, modal/page, back nav, console, network) |

Phases 1–5 always run. Phases 6–7 run only when `involves_frontend == true` (the pipeline orchestrator determines this from the task description).

**Precedence:** `CLAUDE.md > persona-database > persona-dotnet8-microservices > csharp-persona > doc-governance`.

Full persona index → `.claude/context/personas.md`. Pipeline orchestrator → `.claude/agents/pipeline.md`.

---

## 0.1 Project Policies (override persona defaults)

- **Target framework:** .NET 8.0
- **Error responses:** ProblemDetails (RFC 7807). `title` = machine code, `detail` = developer English. See §0.3.
- **Mapping:** AutoMapper only
- **Logging:** NLog with structured message templates
- **ORM:** EF Core, one `DbContext` per domain (Auth, Customers, Inventory, Fulfillment, Purchasing, EventLog)
- **Validation:** FluentValidation (use `.WithErrorCode(...)` referencing a constant)
- **PK strategy:** INT IDENTITY (or GUID with `NEWSEQUENTIALID()` if explicit GUID is required)
- **API versioning:** URL-based (`/api/v1/`)
- **Authentication:** JWT-based with RBAC via `[RequirePermission("resource:action")]` (see `SDD-AUTH-001`)
- **Frontend:** Vue.js 3 SPA, Composition API, TypeScript, Vue Router, Pinia. Vuetify components.

### Configuration File Policy

- Only `.template` files are tracked in git. Real `appsettings.json` / `app.config` / `web.config` are gitignored.
- Templates use `<PLACEHOLDER>` for connection strings, secrets, keys.
- When adding a new config key, update the matching `.template` file.
- Never commit real secrets. Developers copy `appsettings.json.template` → `appsettings.json` and fill in real values.

Full configuration keys & port mapping → `.claude/context/config.md`.

---

## 0.2 Specification Alignment Gate

Before implementing any task, check alignment with existing specifications:

- `docs/core/SDD-*.md` — Core business pipeline
- `docs/domain/SDD-*.md` — Domain capabilities
- `docs/integration/SDD-*.md` — External integrations
- `docs/infrastructure/SDD-*.md` — Cross-cutting concerns
- `docs/changes/CHG-*.md` — Change specs (proposed work)

If a request is outside scope, contradicts a spec, or is ambiguous — **STOP and clarify**.

---

## 0.3 Always-Active Cross-Cutting SDDs (MANDATORY pre-flight)

**These rules apply to EVERY code change regardless of domain. Read or recall them BEFORE writing code that touches their surface. They encode rules that are commonly missed and have already caused incidents in this project.**

### A. Backend (every endpoint, service, event publisher)

| Concern | Spec(s) | Hard rules you MUST satisfy |
|---|---|---|
| **Correlation ID propagation** | `SDD-INFRA-001` §2.1–2.2, `CHG-ENH-006`, `SDD-OBS-001` | Inject `ICorrelationIdAccessor`; copy `CorrelationId` onto every published MassTransit event; do NOT bypass `CorrelationIdMiddleware`; never log without the ambient correlation scope; outbound HttpClient calls go through typed clients that include `CorrelationIdDelegatingHandler`. |
| **Error codes & ProblemDetails** | `CHG-ENH-005` | All `Result.Failure(...)` and `.WithErrorCode(...)` calls reference a constant in `Warehouse.Common/ErrorCodes/<Domain>ErrorCodes.cs` — **never** raw string literals. `title` = machine code (SCREAMING_SNAKE_CASE); `detail` = developer English; `type` = `https://warehouse.local/errors/{code}`. Validation responses MUST use the customized factory (codes in `errors` dictionary, not English). Add a matching `errors.<CODE>` entry in `frontend/src/shared/i18n/locales/{en,bg}.ts` in the SAME PR. |
| **Auth / RBAC** | `SDD-AUTH-001`, `SDD-INFRA-001` §2.3 | Every controller uses `[RequirePermission("resource:action")]`. JWT decoded via `Warehouse.Infrastructure` registration — do NOT add bespoke auth. Audit-worthy state changes publish to `auth.UserActionLogs` via `IAuditService` (in the `auth-service` repo) or to EventLog. |
| **Sequence generation** | `SDD-INFRA-003` | Human-readable numbers (SO, PO, RMA, PL, SH, …) come from `ISequenceGenerator` — never hand-rolled formatting. |
| **Domain events** | `SDD-EVTLOG-001`, `.claude/context/infrastructure.md` (MassTransit section) | Event records live in `Warehouse.ServiceModel/Events/`, are `sealed record` with `required` properties + `CorrelationId`. Publishing is fire-and-forget wrapped in try/catch. |
| **Caching** | `.claude/context/infrastructure.md` (Redis section) | Cache only lookup/reference data, key pattern `{service}:{entity}:all`. Transactional data (stock levels, movements, orders) MUST NOT be cached. Invalidate on any write. |
| **ISA-95 compliance** | `.claude/context/isa95.md` | New entities classified; new operations mapped; spec references ISA-95 part/section; immutable events for state changes; movement reason codes from the ISA-95 reference. |

### B. Frontend (every view, composable, dialog)

| Concern | Spec(s) | Hard rules you MUST satisfy |
|---|---|---|
| **i18n placeholder/text sync** | `CHG-ENH-005`, `SDD-UI-001`, `SDD-UI-002` | Every `t('foo.bar')` key MUST exist in BOTH `en.ts` and `bg.ts`. Adding/renaming a key requires updating both files in the SAME PR. Backend error codes added to `*ErrorCodes.cs` MUST have matching `errors.<CODE>` entries on the frontend. Never let raw key paths render in UI. |
| **Form display mode (modal vs page)** | `SDD-UI-002` | All CRUD form organisms accept a `mode: 'dialog' \| 'page'` prop. List views read `layout.isPageMode` and EITHER `router.push` the `*CreatePage`/`*EditPage` route OR open the `*FormDialog` — never both. Page-mode pages embed the same organism inside a `v-card` with a Back button that routes via the shared `useGoBack` composable. |
| **Layout density (compact / comfortable)** | `SDD-UI-001` (Layout store) | Every Vuetify `v-data-table`, `v-table`, `v-card`, `v-list`, `v-text-field`, etc. takes `:density="vm.layout.vuetifyDensity"`. Spacing classes derive from `vm.layout.isCompact ? 'mb-2 pa-3' : 'mb-4 pa-4'`. Never hard-code `density="compact"` or padding values that ignore the user's preference. |
| **Back navigation** | `SDD-UI-002` + `useGoBack` (`frontend/src/shared/composables/useGoBack.ts`) | All detail/create/edit page `goBack` implementations call `useGoBack().goBack({ name: '<listing>' })` — never hard-code `router.push({ name: '<listing>' })`. The fallback route is the listing; the actual back jumps to the previous in-app entry. |
| **Navigation strategy & search params** | `CHG-REFAC-012` | New views should use `useNavigationStrategy` + `useSearchParams` from `frontend/src/shared/composables/` instead of inlining `if (isPageMode) router.push(...) else showDialog = true` and ad-hoc filter-watcher patterns. |
| **API error mapping** | `CHG-ENH-005`, `frontend/src/shared/utils/getApiErrorMessage.ts` | All `catch` blocks in composables MUST forward errors through `notification.error(getApiErrorMessage(err, t))`. Do NOT show `err.message`, raw `data.detail`, or `err.response.status` directly. |
| **Correlation ID on outbound** | `CHG-ENH-006` Group F | The Axios client MUST send `X-Correlation-ID` on every request (generate a UUID per request, attach via request interceptor). Do NOT bypass the shared axios instance. |

### C. Nomenclature / Reference Data

`SDD-NOM-001` — Country / state / city / currency dropdowns load from the Nomenclature API. Never hard-code dropdown options for reference data. Use the shared `useNomenclature` composable.

### D. Multi-company (if/when applicable)

`SDD-COMP-001` — Tenancy filters. When introducing data that is per-company, follow the company-scoping pattern defined here.

### When in doubt

If your work touches a row above but you have not opened the linked spec in this session — **STOP and read it before writing code**. Bugs in this project's recent history (correlation IDs missing on events, raw i18n keys in UI, back-button always returning to listing, hard-coded density) all came from skipping this pre-flight.

If a rule in this section conflicts with a domain SDD, the domain SDD wins for the specific behavior — but log the divergence in the change spec.

---

## 0.4 Context File Index (read on demand)

The main CLAUDE.md (this file) is intentionally short so it always fits in your working context. Heavier reference material lives in `.claude/context/`. **Open a sub-file only when your task requires it.**

| When you are working on … | Read this file |
|---|---|
| Pipeline phases, persona selection, agent invocation | `.claude/context/personas.md` |
| ISA-95 classification, activity mapping, ERP integration | `.claude/context/isa95.md` |
| Adding/moving projects, wiring references, solution layout | `.claude/context/structure.md` |
| Entities, schemas, cross-context FK rules, migrations | `.claude/context/entities.md` |
| Health checks, Redis, MassTransit, Polly, feature flags, observability | `.claude/context/infrastructure.md` |
| Config keys, service ports, endpoint spec pointers | `.claude/context/config.md` |
| Exact paths to a controller, DbContext, shared util, frontend store | `.claude/context/file-paths.md` |
| Spec format and category placement | `docs/README.md`, `~/.claude/rules/spec-writing.md` |
| Spec ↔ test ↔ code traceability | `docs/cross-reference-map.md` |

If the answer to "do I need this?" is not obvious from the table, prefer NOT loading the file — the always-active rules in §0.3 cover most cross-cutting work without extra context.

---

## 1. Project Purpose

Warehouse Management System (WMS) — a monorepo containing .NET 8 backend microservices and a Vue.js Single Page Application (SPA) frontend. The system manages warehouse operations including inventory, storage locations, inbound/outbound shipments, production execution, and quality inspections. **The system is designed to conform to the ISA-95 (IEC 62264) standard** for enterprise–operations integration (see `.claude/context/isa95.md`).

**Scope:** This solution covers ISA-95 Level 3 (Manufacturing Operations Management). Level 4 systems (Finance, Planning) live outside this solution — **Finance is implemented as a separate project in its own repository** and integrates with Warehouse via the published MassTransit event mesh and Gateway read APIs. See `docs/MICROSERVICES-PLAN.md` §Phase 4 §10 for the integration boundary.

**Architecture:** Monorepo with multiple backend microservices sharing common libraries, and a single Vue.js SPA frontend that consumes the backend REST APIs through the YARP Gateway. Current in-scope services: Auth, Customers, Inventory, Purchasing, Fulfillment, Production, Quality, Nomenclature, EventLog, Gateway, Frontend.

---

## 2. SDD Documentation Structure (TWO-TIER)

### Tier 1 — System Specs (`SDD-*`)

Describe current implemented behavior. Source of truth.

| Category | Folder | Purpose |
|---|---|---|
| Core | `docs/core/` | Primary workflows and entities |
| Domain | `docs/domain/` | Secondary features, metadata |
| Integration | `docs/integration/` | External system integrations |
| Infrastructure | `docs/infrastructure/` | Auth, filtering, observability |

### Tier 2 — Change Specs (`CHG-*`)

Describe proposed changes. Live in `docs/changes/`.

| Prefix | Use For |
|---|---|
| `CHG-FEAT-NNN` | New features or capabilities |
| `CHG-ENH-NNN` | Enhancements to existing behavior |
| `CHG-FIX-NNN` | Bug fixes |
| `CHG-REFAC-NNN` | Refactoring (no behavior change) |
| `CHG-DEBT-NNN` | Technical debt reduction |

---

## 3. Naming Conventions

| Item | Convention | Example |
|---|---|---|
| Controller | `{Entity}Controller` | `InventoryController` |
| Service interface | `I{Entity}Service` | `IInventoryService` |
| Service implementation | `{Entity}Service` | `InventoryService` |
| Repository interface | `I{Entity}Repository` | `IInventoryRepository` |
| Repository implementation | `{Entity}Repository` | `InventoryRepository` |
| DTO | `{Entity}Dto` | `InventoryItemDto` |
| Request model | `{Action}{Entity}Request` | `CreateInventoryItemRequest` |
| Response model | `{Entity}Response` | `InventoryItemResponse` |
| AutoMapper profile | `{Entity}MappingProfile` | `InventoryMappingProfile` |
| Validator | `{Action}{Entity}RequestValidator` | `CreateInventoryItemRequestValidator` |
| EF Core config | `{Entity}Configuration` | `InventoryItemConfiguration` |
| DB entity | `{Entity}` (no suffix) | `InventoryItem` |
| Test class | `{ClassUnderTest}Tests` | `InventoryServiceTests` |
| Domain event | `{Entity}{PastTenseVerb}Event` | `StockMovementRecordedEvent` |
| Feature flag constant | `Enable{Feature}` | `EnableDatabaseSeeding` |
| Cache key | `{service}:{entity}:all` | `inventory:product-categories:all` |
| Error code constant | `SCREAMING_SNAKE_CASE` | `INVALID_SO_STATUS_TRANSITION` |

---

## 4. Known Deviations from Persona Standards

| # | Deviation | Reason | Plan |
|---|---|---|---|
| 1 | `Nullable` enabled in `.csproj` | Default template setting | Review — may disable if not desired |
| 2 | `ImplicitUsings` enabled | Default template setting | Review — may disable for explicit control |
| 3 | `Warehouse.Mapping` references multiple DBModel projects | Shared AutoMapper profiles | Split per-domain if isolation becomes critical |
| 4 | MassTransit events are fire-and-forget (try/catch) | No outbox pattern yet | Replace with MassTransit transactional outbox when guaranteed delivery is required |

---

## 5. Git Commit Authoring

- **Do NOT** add `Co-Authored-By: Claude` or any AI attribution trailer to commit messages.
- Commits must appear as authored solely by the user's git profile.
- No AI tooling references in commit messages, branch names, or PR descriptions unless explicitly requested.

---

## 6. Task Reporting

Every completed task is logged to `reporting/YYYY-MM.md` per `~/.claude/rules/reporting.md`. Append one row per task with DateTime, Description, Tokens, $ Total, Time, Subagents, per-agent cost breakdown.
