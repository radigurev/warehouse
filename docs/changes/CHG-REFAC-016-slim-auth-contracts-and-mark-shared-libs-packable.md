# CHG-REFAC-016 — Move Auth API contracts to Warehouse.Auth.Contracts and mark shared libs packable

> Status: Implemented
> Last updated: 2026-05-27
> Owner: TBD
> Priority: P2

## 1. Context & Scope

**Why this change is needed:**
Follow-up to `CHG-REFAC-015` and the Auth-extraction effort. For the Auth service to move to its own repository while consuming shared code as NuGet packages (GitHub Packages, wired in Phase 0), the Auth-specific request/response/DTO contracts must not live inside the monorepo-wide `Warehouse.ServiceModel` (which aggregates every domain's contracts). This change relocates only the Auth API surface contracts into the already-created `Warehouse.Auth.Contracts` package, and marks the coarse shared libraries (`Warehouse.Common`, `Warehouse.ServiceModel`, `Warehouse.Infrastructure`) as packable so the standalone Auth repo can reference them. Per the agreed **hybrid** approach, `Warehouse.Infrastructure` is published whole (Auth uses ~80% of it); its decomposition is deferred to a separate, Finance-driven effort.

**Scope:**
- [x] Backend API changes (contract relocation, namespaces, packability)
- [ ] Database schema changes
- [ ] Frontend changes
- [x] Configuration changes (`IsPackable`, publish workflow project list)

## 2. Behavior (RFC 2119)

Pure refactoring — no behavior changes.

- The system MUST keep all Auth API request/response shapes byte-identical (JSON contract unchanged).
- The relocated contracts MUST use the namespace `Warehouse.Auth.Contracts` (flat, matching the already-moved `UserPermissionsResponse`).
- `Warehouse.ServiceModel` MUST retain cross-service event-mesh types that merely relate to auth: `Events/AuthAuditLoggedEvent.cs` and `DTOs/EventLog/AuthEventDto.cs` are NOT moved (they belong to the shared event mesh / EventLog domain).
- `Warehouse.Common`, `Warehouse.ServiceModel`, and `Warehouse.Infrastructure` MUST be marked `<IsPackable>true</IsPackable>` and added to the Phase 0 publish workflow's pack list.
- The solution MUST build with zero errors and all test projects MUST compile after the move.

## 3. Validation Rules

No new validation rules — refactoring only. Existing FluentValidation validators move their `using` to `Warehouse.Auth.Contracts` but assert identically.

## 4. Error Rules

No new error rules.

## 5. Versioning Notes

**API version impact:** None
**Database migration required:** No
**Backwards compatibility:** Fully compatible (in-repo namespace change only; wire contracts unchanged).

## 6. Test Plan

### Unit Tests
- [ ] `[Unit] All existing Auth validator tests pass` — namespace `using` updated, asserts unchanged.

### Integration Tests
- [ ] `[Integration] All existing Auth controller tests pass` (`AuthControllerTests`, `UsersControllerTests`, `RolesControllerTests`, `PermissionsControllerTests`) — verifies request/response contracts unchanged after relocation.

## 7. Detailed Design

### Moved to `Warehouse.Auth.Contracts` (namespace `Warehouse.Auth.Contracts`)
- `DTOs/Auth/`: `UserDto`, `UserDetailDto`, `RoleDto`, `RoleDetailDto`, `PermissionDto`, `AuditLogDto`
- `Requests/Auth/`: `LoginRequest`, `RefreshTokenRequest`, `ChangePasswordRequest`, `CreateUserRequest`, `UpdateUserRequest`, `CreateRoleRequest`, `UpdateRoleRequest`, `AssignRolesRequest`, `CreatePermissionRequest`, `AssignPermissionsRequest`
- `Responses/Auth/`: `LoginResponse`, `RefreshTokenResponse`, `CreateUserResponse`
- (`UserPermissionsResponse` already moved in CHG-REFAC-015.)

All ~32 consumer files (Auth.API controllers, services, interfaces, validators, mapping profile, tests) replace `using Warehouse.ServiceModel.{DTOs,Requests,Responses}.Auth;` with `using Warehouse.Auth.Contracts;`.

### Stays in `Warehouse.ServiceModel`
- `Events/AuthAuditLoggedEvent.cs`, `DTOs/EventLog/AuthEventDto.cs`.

### Packability
- Add `<IsPackable>true</IsPackable>` to `Warehouse.Common`, `Warehouse.ServiceModel`, `Warehouse.Infrastructure`.
- Add those projects to the pack loop in `.github/workflows/publish-packages.yml`.

## Affected System Specs

| Spec ID | Impact |
|---|---|
| SDD-AUTH-001 | Auth API contracts relocate to `Warehouse.Auth.Contracts`. No behavior change. Update Key Files. |
| SDD-EVTLOG-001 | Unaffected — `AuthAuditLoggedEvent` / `AuthEventDto` stay in ServiceModel. |

## Migration Plan
1. **Pre-deployment:** None.
2. **Deployment:** Deploy updated assemblies.
3. **Post-deployment:** Run Auth integration tests.
4. **Rollback:** Revert commit.

## Open Questions
- [ ] Whether `Warehouse.ServiceModel` should eventually be split per-domain (deferred — same Finance-driven decision as the Infrastructure decomposition).
