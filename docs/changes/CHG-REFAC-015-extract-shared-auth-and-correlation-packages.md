# CHG-REFAC-015 — Extract shared auth validation and correlation into publishable packages

> Status: Implemented
> Last updated: 2026-05-27
> Owner: TBD
> Priority: P2

## 1. Context & Scope

**Why this change is needed:**
The Auth service is being promoted to a shared identity provider consumed by both Warehouse and a separate Finance application (own repository). For Finance to authenticate against the same JWTs and enforce the same `resource:action` permissions, the JWT-validation and permission-authorization primitives must be consumable as versioned NuGet packages rather than living inside the monolithic, Warehouse-specific `Warehouse.Infrastructure` library. Today those primitives sit in `Warehouse.Infrastructure` alongside MassTransit, OpenTelemetry, Redis caching, sequence generation, and health checks — so any external consumer would have to drag the entire kitchen sink in just to validate a token.

This change extracts the auth-consumer surface and its correlation dependency into small, focused, publishable packages. It is a pure refactor — **no runtime behavior changes**.

**Scope:**
- [x] Backend API changes (project structure, namespaces, DI wiring)
- [ ] Database schema changes
- [ ] Frontend changes
- [x] Configuration changes (new package references; `nuget.config`, `Directory.Build.props`, publish workflow already added in Phase 0)

## 2. Behavior (RFC 2119)

This is a pure refactoring — no behavior changes.

- The system MUST maintain identical authentication and authorization behavior (token validation, `[RequirePermission]` enforcement, Redis-cache + Auth.API permission resolution, fail-closed on outage) after extraction.
- The system MUST keep correlation-ID propagation behavior identical for both HTTP (`X-Correlation-ID`) and MassTransit consume scopes.
- The system MUST pass all existing unit and integration tests without changes to their assertions (namespace `using` updates excepted).
- The system MUST NOT change any public route, request/response contract, HTTP status code, or error code.
- The extracted `Warehouse.Correlation` package MUST NOT depend on MassTransit, EF Core, Redis, or OpenTelemetry — only on `Microsoft.AspNetCore.App`.
- The extracted `Warehouse.Auth.AspNetCore` package MUST depend only on `Warehouse.Correlation`, `Warehouse.Auth.Contracts`, and the ASP.NET Core JWT/authorization/HTTP-resilience/distributed-cache abstractions it already uses.
- The MassTransit-coupled correlation pieces (`InboundCorrelationFilter<T>`, `CorrelatedPublishExtensions`) MUST remain in `Warehouse.Infrastructure`.
- Each extracted package MUST be marked `<IsPackable>true</IsPackable>` so the Phase 0 publish workflow can pack it.

## 3. Validation Rules

No new validation rules — refactoring only.

## 4. Error Rules

No new error rules — refactoring only. Existing fail-closed behavior (`UserPermissionService` returns an empty permission set and logs a warning when both Redis and Auth.API are unreachable) is preserved verbatim.

## 5. Versioning Notes

**API version impact:** None

**Database migration required:** No

**Backwards compatibility:** Fully compatible. In-repo consumers switch from a single `using Warehouse.Infrastructure.*` surface to the new package namespaces; no behavioral or contract change.

**Package versioning:** New packages start at `0.1.0` (see `src/Directory.Build.props`). CI publishes on `pkg-v*` tags.

## 6. Test Plan

### Unit Tests

- [ ] `[Unit] All existing UserPermissionServiceTests pass` — relocated to `Warehouse.Auth.AspNetCore.Tests`, asserts unchanged.
- [ ] `[Unit] All existing CorrelationIdDelegatingHandlerTests pass` — relocated to `Warehouse.Correlation.Tests`, asserts unchanged.
- [ ] `[Unit] All existing CorrelationIdAccessor / InboundCorrelationFilter tests pass` — accessor tests follow to `Warehouse.Correlation.Tests`; filter tests stay in `Warehouse.Infrastructure.Tests`.

### Integration Tests

- [ ] `[Integration] All existing Auth PermissionValidationTests pass` — verifies the extracted permission resolver still resolves via Redis + Auth.API fallback.
- [ ] `[Integration] Smoke: one protected endpoint per service returns 401 without token, 403 without permission, 200 with permission` — verifies the extracted `[RequirePermission]` pipeline still enforces across services (Auth, Inventory, Fulfillment as representative sample).

## 7. Detailed Design

### New Project: `Warehouse.Correlation` (packable)

Moved from `Warehouse.Infrastructure`, namespace renamed `Warehouse.Infrastructure.{Correlation,Http,Middleware}` → `Warehouse.Correlation`:

- `CorrelationIdAccessor`, `ICorrelationIdAccessor`
- `MutableCorrelationIdAccessor`, `IMutableCorrelationIdAccessor`
- `CorrelationIdDelegatingHandler` (from `Http/`)
- `CorrelationIdMiddleware` (from `Middleware/`)
- `AddCorrelationId()` extension → new `CorrelationServiceCollectionExtensions`

Dependency: `FrameworkReference Microsoft.AspNetCore.App` only.

### New Project: `Warehouse.Auth.Contracts` (packable)

- `UserPermissionsResponse` — moved out of `Warehouse.ServiceModel.Responses.Auth`. Shared by `Warehouse.Auth.API` (producer of `GET /api/v1/users/{userId}/permissions`) and the validation library (consumer). Namespace `Warehouse.Auth.Contracts`.

### New Project: `Warehouse.Auth.AspNetCore` (packable)

Moved from `Warehouse.Infrastructure`, namespace renamed → `Warehouse.Auth.AspNetCore`:

- `Authorization/` — `PermissionRequirement`, `RequirePermissionAttribute`, `PermissionPolicyProvider`, `PermissionAuthorizationHandler`, `IUserPermissionService`, `UserPermissionService`, `BearerTokenForwardingHandler`
- `Configuration/JwtSettings.cs`
- `AddWarehouseAuthentication(...)` and `AddWarehousePermissionValidation(...)` → new `AuthServiceCollectionExtensions`

Dependencies: `Warehouse.Correlation`, `Warehouse.Auth.Contracts`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.Extensions.Http.Resilience`, `Microsoft.Extensions.Caching.Abstractions`, `FrameworkReference Microsoft.AspNetCore.App`.

### Changes to `Warehouse.Infrastructure`

- Remove the `Authorization/` folder, `Configuration/JwtSettings.cs`, the correlation-core files, and the two auth extension methods from `ServiceCollectionExtensions`.
- Add `ProjectReference` to `Warehouse.Correlation` and `Warehouse.Auth.AspNetCore`.
- `InboundCorrelationFilter<T>` and `CorrelatedPublishExtensions` remain; update their `using` to `Warehouse.Correlation`.
- `AddWarehouseMessageBus` / `AddWarehouseHttpClient` keep working (they reference correlation types via the new package, flowing transitively).

### Consumer changes (10 services)

Each `Program.cs` adds `using Warehouse.Auth.AspNetCore;` (and `using Warehouse.Correlation;` where it references accessors directly). `ProjectReference`s flow transitively through `Warehouse.Infrastructure`, but each API also gains an explicit `ProjectReference` to `Warehouse.Auth.AspNetCore` to make the dependency intentional. No logic changes.

### Namespace strategy

New namespaces (not assembly-spanning aliases) — chosen for clean package boundaries per the agreed design. Mechanical `using` updates across affected files; no behavior touched.

## Affected System Specs

| Spec ID | Impact |
|---|---|
| SDD-AUTH-001 | §2.2–2.3 — JWT validation and RBAC enforcement primitives move to `Warehouse.Auth.AspNetCore`. Behavior unchanged. Update "Key Files" references. |
| SDD-INFRA-001 | §2.1–2.2 — correlation accessors/handler/middleware move to `Warehouse.Correlation`; MassTransit filter stays. Update file references. |
| CHG-ENH-004 | Real-time permission validation now lives in the extracted package — same logic. |
| CHG-FIX-001 | `BearerTokenForwardingHandler` moves with the auth package — bearer-forwarding fix preserved. |
| CHG-ENH-006 / CHG-ENH-008 | Correlation propagation files relocate; behavior and spec rules unchanged. |

## Migration Plan

1. **Pre-deployment:** None — in-repo project references resolve at build. GitHub Packages publish (Phase 3) is independent.
2. **Deployment:** Deploy updated assemblies; no schema or config-value changes.
3. **Post-deployment:** Verify health endpoints and run the per-service auth smoke test.
4. **Rollback:** Revert the commit — no data migration.

## Open Questions

- [ ] Final package names: `Warehouse.Auth.AspNetCore` vs a vendor-neutral name (e.g. `M2M.Auth.AspNetCore`) for use by Finance. Defaulting to `Warehouse.Auth.*` until Finance integration (Phase 5) confirms naming.
