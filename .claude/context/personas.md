# Personas & Execution Pipeline (full detail)

> Loaded on demand. CLAUDE.md §0 has the brief pipeline summary and the precedence rule.
> Read this file only when invoking or designing pipeline phases.

## Execution Pipeline

```
1. spec-writer
2. implement            (backend C#)
3. test                 (backend tests)
4. validate             (spec ↔ code ↔ tests)
5. isa95-validate
6. implement-frontend     ┐ only if SPA changes are needed
7. ui-validate            ┘ (Chrome DevTools MCP)
```

| Phase | Agent (location) | Persona Category | Base Persona | Purpose |
|---|---|---|---|---|
| **1. Spec Writer** | `spec-writer` (global) | `~/.claude/personas/spec-writer/` | `doc-governance.md` | Write or update the SDD specification before any code is written |
| **2. Backend Implementator** | `implement` (global) | `~/.claude/personas/implementator/` | `csharp-persona.md` | Write production-ready C# code that fulfills the specification |
| **3. Tester** | `test` (global) | `~/.claude/personas/tester/` | `csharp-persona.md` | Write tests that verify the implementation matches the specification |
| **4. Spec Validator** | `validate` (global) | `~/.claude/personas/validator/` | `doc-governance.md` | Validate that the spec, code, and tests are all in sync |
| **5. ISA-95 Validator** | `isa95-validate` (project-local) | `.claude/agents/isa95-validate.md` | `.claude/context/isa95.md` | Validate ISA-95 compliance of entities, operations, specs, and domain boundaries |
| **6. Frontend Implementator** | `implement-frontend` (global) | reads project `CLAUDE.md` §0.3 (B) | Vue 3 + TypeScript + Vuetify conventions | Write Vue 3 / TS frontend code (components, composables, stores, i18n, routes) |
| **7. UI Validator** | `ui-validate` (global) | Chrome DevTools MCP | — | Drive the running SPA in a real browser; verify golden path, i18n, density, modal/page mode, back navigation, error toasts, console & network |

## ISA-95 Validator (Phase 5 — local agent)

| Concern | Agent File |
|---|---|
| ISA-95 compliance validation | `.claude/agents/isa95-validate.md` |

The ISA-95 validator is a **project-local agent** (not global). It validates new and existing work against the ISA-95 (IEC 62264) standard as defined in `.claude/context/isa95.md`. It checks:

1. **Entity Classification** — all entities classified under ISA-95 object model
2. **Activity Model Alignment** — operations mapped to ISA-95 activity functions
3. **Spec ISA-95 References** — SDD specs reference applicable ISA-95 part/section
4. **Equipment Hierarchy** — Enterprise → Site → Area → Storage Unit respected
5. **Material Traceability** — Definition → Lot → Sublot chain maintained
6. **Movement Reason Codes** — aligned with ISA-95 base types
7. **Domain Boundaries** — microservices map to single ISA-95 domain
8. **Immutable Events** — state-changing operations produce immutable records
9. **Terminology Compliance** — names prefer ISA-95 terms, grandfathered exceptions noted

The local pipeline (`.claude/agents/pipeline.md`) orchestrates all 5 phases.

## Implementator Personas

| Concern | Persona File |
|---|---|
| Base code standards | `~/.claude/personas/csharp-persona.md` |
| .NET 8 REST Microservices | `~/.claude/personas/implementator/persona-dotnet8-microservices.md` |
| Database (EF Core, migrations) | `~/.claude/personas/implementator/persona-database.md` |
| MongoDB (if added later) | `~/.claude/personas/implementator/persona-mongodb.md` |

## Tester Personas

| Concern | Persona File |
|---|---|
| Base (always-on) | `~/.claude/personas/tester/tester-base.md` |
| EF Core / ORM tests | `~/.claude/personas/tester/tester-ef-orm.md` |
| API integration tests | `~/.claude/personas/tester/tester-integration.md` |

## Precedence

```
CLAUDE.md > persona-database > persona-dotnet8-microservices > csharp-persona > doc-governance
```
