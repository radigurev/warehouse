# Warehouse — Spec-Driven Development (SDD) Documentation

> Last updated: 2026-05-26

## Documentation Structure

This project uses a **two-tier documentation model** and conforms to **ISA-95 (IEC 62264)** for enterprise–operations integration. The full ISA-95 reference lives in `.claude/context/isa95.md`; the always-active cross-cutting rules summary lives in `CLAUDE.md` §0.3.

**Scope:** This solution covers ISA-95 Level 3 (Manufacturing Operations Management) — Auth, Customers, Inventory, Purchasing, Fulfillment, Production, Quality + cross-cutting infrastructure. Level 4 systems (Finance, Planning) live outside this solution; Finance specifically is a separate project that integrates with Warehouse via the published MassTransit event mesh and Gateway read APIs — see `source/MICROSERVICES-PLAN.md` §Phase 4 §10 for the integration boundary.

### Tier 1 — System Specs (`SDD-*`)

System specs describe the **current, implemented behavior** of the system. They are the source of truth for what the code does today. Each spec has a unique ID and lives in a categorized subfolder. All specs MUST reference applicable ISA-95 parts/sections in their Context block.

### Tier 2 — Change Specs (`CHG-*`)

Change specs describe **proposed changes** to the system. They reference the system specs they affect and include migration plans, rollback strategies, and acceptance criteria. Change specs live in `docs/changes/`.

## Development Pipeline (7 phases)

The orchestrator at `.claude/agents/pipeline.md` runs these phases in order. Phases 6–7 run only when the work touches the SPA.

```
1. spec-writer
2. implement              (backend C#)
3. test                   (backend tests)
4. validate               (spec ↔ code ↔ tests)
5. isa95-validate         (project-local)
6. implement-frontend       ┐ only if SPA changes
7. ui-validate              ┘ (Chrome DevTools MCP)
```

1. **spec-writer** — Write or update the SDD specification before any code is written.
2. **implement** — Write production-ready C# code that fulfills the specification (auto-detects stack: .NET 8 / 4.8 / WinForms).
3. **test** — Write NUnit tests that verify the implementation matches the specification.
4. **validate** — Verify the spec, code, and tests are all in sync; flag missing coverage and orphan tests.
5. **isa95-validate** — Verify ISA-95 compliance of new/changed entities, operations, and specs. Project-local agent.
6. **implement-frontend** — Write Vue 3 / TypeScript code (components, composables, stores, i18n keys, routes). Enforces `CLAUDE.md` §0.3 (B) — i18n both locales, modal/page mode, density, `useGoBack`, `getApiErrorMessage`, `X-Correlation-ID`.
7. **ui-validate** — Drive the running SPA in a real browser via Chrome DevTools MCP. Verifies golden path, raw-key detection in both locales, density toggle, modal/page mode, back navigation, error toasts, console & network.

Each phase is a separate agent invocation. The pipeline orchestrator does no work itself — it coordinates handoffs via `.pipeline/state.json`.

## Conventions

### Spec ID Format

- System specs: `SDD-<DOMAIN>-<NNN>` (e.g., `SDD-INV-001`, `SDD-AUTH-001`)
- Change specs: `CHG-<TYPE>-<NNN>` (e.g., `CHG-FEAT-001`, `CHG-FIX-002`)

### Change Spec Prefixes

| Prefix | Use For |
|---|---|
| `CHG-FEAT-NNN` | New features or capabilities |
| `CHG-ENH-NNN` | Enhancements to existing behavior |
| `CHG-FIX-NNN` | Bug fixes |
| `CHG-REFAC-NNN` | Refactoring (no behavior change) |
| `CHG-DEBT-NNN` | Technical debt reduction |

### Test Naming

Test classes reference spec IDs: `{TestClassName}_SDD_{DOMAIN}_{NNN}_{Description}`

### XML Doc References

```csharp
/// <para>
/// Specification reference:
/// SDD-XXX-NNN – Title (see docs/{category}/SDD-XXX-NNN-description.md).
/// </para>
```

## Directory Structure

| Path | Purpose |
|---|---|
| `docs/core/` | Core business pipeline — primary workflows and entities |
| `docs/domain/` | Domain-specific capabilities — secondary features, metadata |
| `docs/integration/` | External system integrations — ERP, external APIs |
| `docs/infrastructure/` | Cross-cutting concerns — auth, filtering, observability |
| `docs/changes/` | Change specs (proposed modifications to the system) |

## System Spec Registry

| ID | Category | Title | ISA-95 Reference | Status |
|---|---|---|---|---|
| SDD-AUTH-001 | Infrastructure | Authentication and Authorization | Part 2, Section 6 — Personnel Model | Implemented |
| SDD-UI-001 | Core | Auth Administration SPA | — | Implemented |
| SDD-UI-002 | Domain | Form Display Mode (Modal vs Page) | — | Implemented |
| SDD-UI-003 | Domain | User Settings | — | Implemented |
| SDD-UI-004 | Core | Purchasing SPA | — | Implemented |
| SDD-UI-005 | Core | Fulfillment SPA | — | Implemented |
| SDD-CUST-001 | Domain | Customers and Accounts | — | Implemented |
| SDD-NOM-001 | Domain | Nomenclature Reference Data | Cross-cutting (reference data) | Implemented |
| SDD-INV-001 | Core | Products and Catalog | Part 2, Section 7 — Material Model | Implemented |
| SDD-INV-002 | Core | Stock Management | Part 2 Section 7 + Part 3 — Inventory Operations | Implemented |
| SDD-INV-003 | Core | Warehouse Structure | Part 2 Section 5 + Part 3 — Inventory Operations | Implemented |
| SDD-INV-004 | Core | Stocktaking | Part 3 — Inventory Counting | Implemented |
| SDD-INV-005 | Core | Batch Creation on Goods Receipt | Part 2 Section 7 — Material Lot | Implemented |
| SDD-PURCH-001 | Core | Procurement Operations | Part 3 — Material Receipt | Implemented |
| SDD-FULF-001 | Core | Fulfillment Operations | Part 3 — Material Shipment | Implemented |
| SDD-PROD-001 | Core | Production Operations | Part 3 §6.5 — Production Execution Management; Part 2 §5 — Equipment Model (Work Center) | Implemented |
| SDD-QUAL-001 | Core | Quality Operations | Part 3 §6.6 — Quality Test Execution Management; Part 2 §7 — Material Status (Quality Hold) | Implemented |
| SDD-UI-007 | Core | Quality Operations SPA | — | Implemented |
| SDD-INFRA-001 | Infrastructure | Shared Infrastructure & Middleware | Cross-cutting (all parts) | Implemented |
| SDD-INFRA-002 | Infrastructure | API Gateway | Cross-cutting | Implemented |
| SDD-INFRA-003 | Infrastructure | Sequence Generation | Cross-cutting | Implemented |
| SDD-EVTLOG-001 | Infrastructure | Centralized Event Logging | Cross-cutting (Part 3 — Operations Events) | Implemented |
| SDD-OBS-001 | Infrastructure | Observability | Cross-cutting (Part 3 — Operations Events) | Implemented |
| SDD-COMP-001 | Infrastructure | Multi-Company Support | Part 2, Section 5 — Equipment Model (Enterprise) | Draft |

## Change Spec Registry

| ID | Title | Affected System Specs | Status |
|---|---|---|---|
| CHG-ENH-001 | Auth SPA UI Redesign | SDD-UI-001 | Implemented |
| CHG-ENH-001-NOM | Nomenclature Integration | SDD-NOM-001, SDD-CUST-001, SDD-PURCH-001, SDD-FULF-001 | Implemented |
| CHG-ENH-002 | Audit UX and Navigation Improvements | SDD-UI-001, SDD-AUTH-001 | Implemented |
| CHG-ENH-003 | Server-Side Pagination | SDD-AUTH-001, SDD-CUST-001, SDD-INV-001 | Implemented |
| CHG-ENH-004 | Realtime Permission Validation | SDD-AUTH-001, SDD-UI-001 | Implemented |
| CHG-ENH-005 | Error Code Localization Contract | SDD-INFRA-001, SDD-AUTH-001, SDD-CUST-001, SDD-INV-001–004, SDD-UI-001 | Implemented |
| CHG-ENH-006 | Correlation ID Propagation Gaps | SDD-INFRA-001, SDD-OBS-001 | Implemented |
| CHG-REFAC-001 | Infrastructure Extraction and Service Split | SDD-AUTH-001 | Implemented |
| CHG-REFAC-002 | Move Gateway to Infrastructure | SDD-INFRA-002 | Implemented |
| CHG-REFAC-003 | State Pattern — Workflow State Machines | SDD-PURCH-001, SDD-FULF-001 | Implemented |
| CHG-REFAC-004 | Template Method — Service Base Classes | SDD-INFRA-001 | Implemented |
| CHG-REFAC-005 | Strategy Pattern — Movement, Sorting, Mapping | SDD-INV-002, SDD-EVTLOG-001 | Implemented |
| CHG-REFAC-006 | Chain of Responsibility — Validation Pipelines | SDD-INFRA-001 | Implemented |
| CHG-REFAC-007 | Decorator Pattern — Cache and Event Resilience | SDD-INFRA-001 | Implemented |
| CHG-REFAC-008 | Factory Pattern — Generic EventLog Consumer | SDD-EVTLOG-001 | Implemented |
| CHG-REFAC-009 | Facade Pattern — StockLevelManager | SDD-INV-002 | Implemented |
| CHG-REFAC-010 | Builder & Bridge — Entity Construction | SDD-PURCH-001, SDD-FULF-001 | Implemented |
| CHG-REFAC-011 | Frontend CRUD API Factory and List View Composable | SDD-UI-001 | Implemented |
| CHG-REFAC-012 | Frontend Navigation Strategy and Utilities | SDD-UI-001 | Implemented |
| CHG-REFAC-013 | SOLID Principle Violation Fixes | Cross-cutting | Implemented |
| CHG-FEAT-007 | Fulfillment Product Price Catalog | SDD-FULF-001, SDD-AUTH-001 | Implemented |
| CHG-FEAT-008 | Inventory Consumers for Production Events (`MaterialConsumedEvent`/`ProductionOutputEvent`) — closes the SDD-PROD-001 ISA-95 Part 2 §7 Material Movement loop; introduces `SourceEventId` idempotency on `StockMovement` | SDD-INV-002, SDD-PROD-001 | Active |
| CHG-FEAT-009 | Quality Hold Enforcement in Fulfillment Pick-List Generation — new `IQualityClient` typed HttpClient + `GET /quality-holds/active-check`; `PickListService.GenerateAsync` fails with 409 `PRODUCT_ON_QUALITY_HOLD` when any requested product has an active hold | SDD-QUAL-001, SDD-FULF-001 | Active |
| CHG-FEAT-010 | Per-Product Quality Test Requirement Mapping — new `ProductQualityTestRequirement` entity + admin endpoints; consumers create inspections only for products with matching active requirements (replaces v1 all-Active Cartesian) | SDD-QUAL-001 | Active |
| CHG-ENH-007 | Cross-Service Validation via Typed HttpClients — `IInventoryClient` + `ICustomerClient` + `IQualityClient` registered via `AddWarehouseHttpClient` with Polly retry/circuit/timeout and JWT forwarding | SDD-INFRA-001, SDD-FULF-001, SDD-PURCH-001, SDD-QUAL-001 | Active |
| CHG-ENH-008 | Consumer-Side Correlation ID Propagation + Negative On-Hand Warning — scoped `IMutableCorrelationIdAccessor` + open-generic `InboundCorrelationFilter<T>` wired in `AddWarehouseMessageBus`; downstream events from consumer scopes now carry the inbound CorrelationId | SDD-INFRA-001, SDD-OBS-001, SDD-INV-002 | Active |
| CHG-FIX-001 | Bearer token forwarding in IUserPermissionService HttpClient | SDD-AUTH-001 | Implemented |
| CHG-FIX-002 | Sales Order Create Frontend Alignment — fixed Customer + Product dropdown pagination bugs; SO Create form aligned to backend contract | SDD-UI-005, SDD-FULF-001 | Implemented |
| CHG-REFAC-014 | Adopt SequenceGenerator across services | SDD-INFRA-003 | Implemented |

## Status Legend

| Status | Meaning |
|---|---|
| `Draft` | Spec is being written, not yet reviewed |
| `Review` | Spec is ready for review |
| `Approved` | Spec is approved, implementation can begin |
| `Active` | Spec describes current implemented behavior (actively maintained) |
| `Implemented` | Spec describes current implemented behavior |
| `Deprecated` | Spec is no longer active |

## ID Allocation — Next Available

| Prefix | Next ID |
|---|---|
| `SDD-AUTH` | 002 |
| `SDD-CUST` | 002 |
| `SDD-NOM` | 002 |
| `SDD-INV` | 006 |
| `SDD-PURCH` | 002 |
| `SDD-FULF` | 002 |
| `SDD-PROD` | 002 |
| `SDD-QUAL` | 002 |
| `SDD-UI` | 008 |
| `SDD-COMP` | 002 |
| `SDD-INFRA` | 004 |
| `SDD-EVTLOG` | 002 |
| `SDD-OBS` | 002 |
| `SDD-FILT` | 001 |
| `CHG-FEAT` | 011 |
| `CHG-ENH` | 009 |
| `CHG-FIX` | 003 |
| `CHG-REFAC` | 015 |
| `CHG-DEBT` | 001 |
