# Phase 0 Foundation Implementation Plan

> **Status: Complete.** Phase 0 foundation is implemented and verified (see the exit criteria below, all of which now pass). The implementation lives in `src/AlcanceOne.{Domain,Application,Infrastructure,Web}` and `tests/AlcanceOne.Api.IntegrationTests`. Remaining product capabilities are tracked in the README "Next steps" section.

This document turns the Phase 0 section of [the main plan](alcance-one-plan.md) into a concrete implementation sequence. It covers the working foundation only: persistence, Identity, tenancy, authorization, seed data, migrations, and the first API surface.

It does **not** implement catalog, POS, storefront, payments, AI, billing workflows, or full admin features yet.

## Goals

By the end of Phase 0, the project should have:

1. PostgreSQL-backed EF Core persistence.
2. ASP.NET Core Identity with tenant-scoped users and vendor-scoped users.
3. A tenant context/resolver used by both API and storefront requests.
4. EF Core global query filters that prevent cross-tenant access.
5. Server-side default-deny permission policies.
6. Seeded vendor and tenant roles with explicit permissions.
7. An initial EF Core migration that applies cleanly to an empty database.
8. Minimal API endpoints for health, login/current user, tenant stores, and vendor tenant listing.
9. Tests proving tenant isolation, vendor/tenant separation, and permission enforcement.

## Non-goals for this phase

Do not implement these yet:

- product/catalog CRUD
- POS sale flow or Dexie sync
- public storefront pages beyond tenant resolution
- Payvessel/SafeHaven integrations
- AI channels or bots
- billing lifecycle
- notifications, media, search internals
- advanced onboarding/import workflows

## Key decisions

| Topic | Decision |
|---|---|
| Persistence | PostgreSQL through EF Core, using Npgsql provider |
| Identity | ASP.NET Core Identity with `Guid` keys |
| App authentication | JWT bearer for Angular PWA; cookie can be added later for Razor Pages storefront sessions |
| User scope | Users are either tenant-scoped or vendor-scoped, never both implicitly |
| Tenant context | API uses authenticated user claims; public storefront uses slug/subdomain |
| Permission storage | `Permission` + `RolePermission` tables from the start so roles can be configurable per tenant |
| Vendor access | Vendor users use separate policies and do not pass through tenant query filters |
| Migration host | `AlcanceOne.Web` is the EF Core startup project; `AlcanceOne.Infrastructure` owns the `DbContext` and migrations |
| Secrets | Development defaults only from `.env`/user-secrets; no secrets in source control |

## Work breakdown

### Step 1 — Add packages and project wiring

Add packages:

```bash
dotnet add src/AlcanceOne.Infrastructure package Microsoft.AspNetCore.Identity.EntityFrameworkCore
dotnet add src/AlcanceOne.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add src/AlcanceOne.Infrastructure package Microsoft.EntityFrameworkCore.Design

dotnet add src/AlcanceOne.Web package Microsoft.EntityFrameworkCore.Design
dotnet add src/AlcanceOne.Web package Microsoft.AspNetCore.Authentication.JwtBearer
```

Optional later if local EF tooling becomes inconvenient:

```bash
dotnet tool install --global dotnet-ef
```

Acceptance:

- solution builds with 0 warnings/errors
- no package versions are hardcoded inconsistently across projects

### Step 2 — Add base domain primitives

Create in `AlcanceOne.Domain/Common`:

- `IEntity<TId>`
- `BaseEntity<TId>`
- `ITenantEntity`
- `IAuditableEntity`
- `ISoftDeletable`

Create foundational enums:

- `UserScope` — `Tenant`, `Vendor`
- `TenantStatus` — `Active`, `Suspended`, `Archived`
- `PermissionScope` — `Tenant`, `Vendor`

Acceptance:

- no EF Core or Identity types in Domain
- base types are usable by all entities without leaking infrastructure concerns

### Step 3 — Add foundation domain entities

Create in `AlcanceOne.Domain/MultiTenancy`:

- `Tenant`
  - `Id`, `Name`, `Slug`, `Status`, `CreatedAt`, `UpdatedAt`
- `Store`
  - `Id`, `TenantId`, `Name`, `Slug`, `CurrencyCode`, `TimeZoneId`, `CreatedAt`, `UpdatedAt`

Create in `AlcanceOne.Domain/Identity`:

- `Permission`
  - `Id`, `Key`, `Scope`, `Description`
- `RolePermission`
  - `RoleId`, `PermissionId`, `TenantId` where applicable

Create in `AlcanceOne.Domain/Audit`:

- `AuditLog`
  - `Id`, `TenantId` nullable, `ActorUserId`, `Action`, `EntityType`, `EntityId`, `Metadata` JSONB, `CreatedAt`

Acceptance:

- every tenant-owned entity implements `ITenantEntity`
- vendor/platform-only entities do not carry `TenantId`
- permission keys match the names already documented in the main plan

### Step 4 — Add Identity entities in Infrastructure

Create in `AlcanceOne.Infrastructure/Identity`:

- `ApplicationUser : IdentityUser<Guid>`
  - `TenantId` nullable
  - `Scope`
  - `FirstName`, `LastName`
  - `Status`
  - `CreatedAt`, `UpdatedAt`

- `ApplicationRole : IdentityRole<Guid>`
  - `Scope`
  - `TenantId` nullable
  - `Description`

Use Identity's user-role and role-claim tables initially, with `RolePermission` as the application-level permission mapping.

Acceptance:

- a vendor user has `Scope = Vendor` and no `TenantId`
- a tenant user has `Scope = Tenant` and a required `TenantId`
- a tenant role has `TenantId`; a vendor role does not

### Step 5 — Add `AppDbContext`

Create in `AlcanceOne.Infrastructure/Persistence`:

- `AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>`

Include `DbSet` mappings for:

- `Tenant`
- `Store`
- `Permission`
- `RolePermission`
- `AuditLog`
- Identity users/roles/user-roles/role-claims

Configuration responsibilities in `Persistence/Configurations`:

- `Guid` keys
- required `TenantId` on tenant-owned entities
- unique tenant slug
- unique store slug per tenant
- JSONB column for `AuditLog.Metadata`
- indexes on `TenantId`, user email, role name, and permission key

Global query filter rule:

- tenant-owned entities are visible only when `ITenantContext.TenantId` is non-null and matches the entity
- vendor context must not disable the tenant filter
- vendor-specific queries use explicit vendor repositories/read models and separate authorization

`SaveChangesAsync` should:

- set `CreatedAt`/`UpdatedAt`
- write `AuditLog` entries through an explicit audit service, not by trying to infer every change automatically

Acceptance:

- a tenant user can never query another tenant's rows through normal `DbSet` access
- a vendor user with null `TenantId` gets no tenant rows through tenant `DbSet` access
- seed/migration code can explicitly use `IgnoreQueryFilters()` where required

### Step 6 — Add tenant context and resolver

Create contracts in `AlcanceOne.Application/MultiTenancy`:

- `ITenantContext`
  - `Guid? TenantId`
  - `UserScope Scope`
  - `Guid? UserId`
  - `Guid? StoreId`

- `ITenantResolver`

Implement in `AlcanceOne.Infrastructure/MultiTenancy`:

- `TenantContext`
- `ClaimsTenantResolver` for API requests
- `SlugTenantResolver` for storefront requests
- `TenantResolutionMiddleware` in `AlcanceOne.Web/Middleware`

Resolution rules:

- Angular API requests resolve tenant from authenticated user claims
- vendor users resolve to vendor scope with no tenant
- public storefront requests resolve tenant from host/slug and must be validated against active tenants
- unresolved tenant for tenant-scoped endpoints returns `403`/`404`, never a default tenant

Acceptance:

- `ITenantContext` is available through dependency injection
- request tests prove API tenant claims and storefront slug both populate the context correctly
- no hidden fallback tenant exists

### Step 7 — Add permission and authorization foundation

Create in `AlcanceOne.Application/Authorization`:

- `PermissionConstants`
- `IPermissionService`
- `PermissionRequirement`
- `TenantScopeRequirement`
- `VendorScopeRequirement`
- authorization handlers

Create in `AlcanceOne.Web/Endpoints` route groups:

- `/api/auth/login`
- `/api/auth/me`
- `/api/tenant/stores`
- `/api/vendor/tenants`
- `/health`

Initial policies:

- `Authenticated`
- `TenantAccess`
- `VendorAccess`
- `CanManageUsers`
- `CanManageTenantSettings`
- `CanReadAnalytics`
- `CanExportAnalytics`
- `CanManagePlatformTenants`
- `CanReadPlatformAnalytics`

Rules:

- default policy requires authentication
- missing permission means deny
- tenant policies require `Scope = Tenant` and matching `TenantId`
- vendor policies require `Scope = Vendor`
- permission checks are resolved server-side from `IPermissionService`, not only from token claims
- UI permission metadata can be returned by `/api/auth/me` for display only

Acceptance:

- anonymous requests are denied
- tenant users cannot call vendor endpoints
- vendor users cannot call tenant data endpoints unless a dedicated vendor operation exists
- cashier cannot manage users or settings by default
- tenant owner can manage tenant users/settings by default

### Step 8 — Seed roles and permissions

Create `IdentitySeeder` and `PermissionSeeder` in `Infrastructure/Identity`.

Seed vendor permissions:

- `platform.tenants.manage`
- `platform.billing.manage`
- `platform.settings.manage`
- `platform.analytics.read`
- `platform.audit.read`

Seed tenant permissions:

- `tenant.settings.manage`
- `users.manage`
- `roles.manage`
- `catalog.read`
- `catalog.manage`
- `inventory.read`
- `inventory.adjust`
- `orders.read`
- `orders.manage`
- `orders.refund`
- `storefront.customize`
- `storefront.publish`
- `support.manage`
- `ai.configure`
- `automation.manage`
- `analytics.read`
- `analytics.export`
- `analytics.configure`
- `billing.manage`

Seed roles:

- vendor: `PlatformSuperAdmin` with all vendor permissions
- tenant: `TenantOwner` with all tenant permissions
- tenant: `StoreManager` with operational permissions but not full user/role/billing control
- tenant: `Cashier` with POS/order/catalog-read permissions only

Seed development data only when explicitly enabled:

- demo tenant
- demo store
- demo tenant owner
- demo cashier

Acceptance:

- seeding is idempotent
- dev credentials come from `.env`/user-secrets/appsettings.Development
- production startup never auto-seeds demo users

### Step 9 — Create and apply the initial migration

Generate:

```bash
dotnet ef migrations add InitialFoundation \
  --project src/AlcanceOne.Infrastructure \
  --startup-project src/AlcanceOne.Web \
  --output-dir Persistence/Migrations
```

Apply only after review:

```bash
dotnet ef database update \
  --project src/AlcanceOne.Infrastructure \
  --startup-project src/AlcanceOne.Web
```

Acceptance:

- migration applies cleanly to an empty PostgreSQL database
- no destructive SQL is generated
- migration includes indexes and JSONB configuration
- seeding can run after migration without conflicting with query filters

### Step 10 — Add tests

Create real tests in the existing test projects.

Domain tests:

- tenant entity invariants
- required `TenantId` rules where applicable
- slug/name validation rules

Application tests:

- `ITenantContext` behavior
- permission service default deny
- role/permission mapping for seeded roles

Integration tests:

- clean database migration applies
- seed produces expected roles/permissions
- login produces correct tenant/vendor scope claims
- tenant user cannot read another tenant's stores
- vendor user cannot call tenant data endpoints through tenant filters
- tenant owner can call `/api/tenant/stores`
- vendor admin can call `/api/vendor/tenants`
- unresolved storefront slug does not resolve to a tenant

Acceptance:

- all tests pass locally against the Docker PostgreSQL database
- tests do not depend on hardcoded production-like credentials

## Suggested implementation order

1. Packages and project references.
2. Domain primitives and foundation entities.
3. Identity entities.
4. `AppDbContext` and configurations.
5. Tenant context/resolver/middleware.
6. Permission service and authorization policies.
7. Seeders.
8. Initial migration.
9. Minimal endpoints.
10. Tests and verification.

## Verification checklist

Run after each meaningful step:

```bash
dotnet restore AlcanceOne.slnx
dotnet build AlcanceOne.slnx -c Release
dotnet test AlcanceOne.slnx -c Release --no-build
```

Before the final Phase 0 review:

```bash
cd client/pos-admin
npm run build

cd ../..
docker compose config
```

Database checks:

```bash
docker compose up -d postgres
dotnet ef migrations list \
  --project src/AlcanceOne.Infrastructure \
  --startup-project src/AlcanceOne.Web
```

## Phase 0 exit criteria

Phase 0 is complete when:

- a clean local database can be created from the migration
- seed data creates vendor and tenant roles/permissions
- a tenant owner can log in and read only their tenant's stores
- a vendor admin can log in and list tenants
- a cashier is denied manager/admin operations
- cross-tenant data access is blocked by tests
- all build, test, Angular, and Docker Compose checks pass

## Resolved implementation decisions

These decisions were confirmed before implementation and recorded in [ADR 0003](decisions/0003-phase-0-foundation-decisions.md).

1. Refresh tokens are implemented now with rotation, hashing, expiry, revocation, and reuse detection.
2. Permissions are resolved server-side from the database with short-lived caching. JWT claims identify the user and scope; they are not the permission source of truth.
3. Custom tenant roles are supported by the schema, but only seeded base roles are exposed in Phase 0.
4. Integration tests use the Docker PostgreSQL database directly.
5. Demo seed data is opt-in through an explicit configuration flag.
