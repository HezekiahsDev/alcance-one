# ADR 0003 — Phase 0 Foundation Decisions

## Status

Accepted

## Context

The Phase 0 foundation plan listed five open decisions before implementation: refresh tokens, permission source of truth, custom tenant roles, integration test database, and demo seed behavior. These choices affect authentication security, authorization correctness, developer experience, and CI reliability, so they are recorded here rather than left implicit.

## Decision

### 1. Refresh tokens are implemented in Phase 0

The API will issue a short-lived JWT access token and a rotating opaque refresh token. Refresh tokens are stored hashed, expire, can be revoked, and are rotated on use. Reuse of a rotated token revokes the token family.

### 2. Permissions are resolved server-side from the database with short-lived caching

JWT access tokens carry stable identity and scope claims: user id, email, scope, tenant id when applicable, and role names. They do not carry permissions as the authorization source of truth.

Permission checks are resolved server-side from `Permission`, `RolePermission`, and Identity role assignments. Results are cached in memory for a short period and can be invalidated explicitly. UI permission metadata returned by `/api/auth/me` is for display only.

### 3. Custom tenant roles are supported by the data model but not exposed in Phase 0

The schema permits tenant-scoped roles and role/permission mappings. Phase 0 seeds only the base roles `TenantOwner`, `StoreManager`, and `Cashier`. There is no role-management UI or custom-role endpoint yet.

### 4. Integration tests use the local Docker PostgreSQL database

Integration tests connect to a dedicated test database in the existing Docker Compose PostgreSQL container. They do not use Testcontainers in Phase 0. CI runs the same PostgreSQL 17 service so local and CI database behavior match.

### 5. Demo seed data is opt-in

Demo tenant, store, and users are created only when `Seed:DemoData` is explicitly enabled. Production never auto-seeds demo users. Foundation permissions and the vendor role are seeded idempotently because they are part of the base security model.

## Consequences

### Positive

- Refresh token reuse is detectable without storing raw tokens.
- Permission changes do not require reissuing every JWT.
- The role model can grow into configurable tenant roles without a schema rewrite.
- Integration tests exercise the same PostgreSQL engine used locally and in CI.
- No accidental demo accounts are created in shared environments.

### Negative

- Permission resolution adds a database lookup, mitigated by short-lived caching.
- Refresh token rotation adds state and requires careful revocation handling.
- Integration tests require a running PostgreSQL service.

## Revisit when

- Multiple vendor operators or resellers require delegated access.
- Permission volume makes per-request database checks too expensive.
- The project adopts a managed test-database provider or Testcontainers.
- A tenant-facing role-management UI is planned.
