# ADR 0005 — Phase 0 Data Integrity and Identity Isolation

## Status

Accepted

## Context

The Phase 0 review left four issues that needed a decision before they could be fixed (ADR 0004 covered the ones that did not):

1. **Users and roles were not tenant-filtered.** `ApplicationUser` and `ApplicationRole` carry `TenantId` but had no query filter, against the rule that every tenant-owned table is filtered. Any `UserManager`/`RoleManager` query saw every tenant's users.
2. **The database enforced no relationships.** There were no foreign keys from `Stores`, `AspNetUsers`, `AspNetRoles`, `RolePermissions` or `RefreshTokens`, and nothing stopped a vendor user from carrying a `TenantId`. Identity's `EmailIndex` is non-unique; email uniqueness was an application-level check only.
3. **Listing stores required `tenant.settings.manage`,** so StoreManager and Cashier could not see their own stores.
4. **Storefront host resolution was loose.** The first label of any host was treated as a tenant slug, so `tenant-a.anything.com` resolved to tenant `tenant-a`.

## Decision

### 1. Strict tenant filter on users and roles, with one explicit bypass for sign-in

- Users and roles get the same deny-by-default filter as other tenant data. A tenant request sees only its own tenant's users and roles, a vendor request only vendor ones, and `None`/`Storefront` see none.
- Sign-in, token refresh and permission resolution need a user before any tenant is known. They read users and roles through `IdentityLookup`, the one sanctioned bypass. It constrains every role result to the user's own scope and tenant, so a stray link to another tenant's role is ignored. Password checks and lockout still go through `SignInManager`/`UserManager`.
- System code (seeding, later background jobs) acts **inside** a context instead of around the filter, using `TenantResolutionResult.ForSystem(scope, tenantId)` and `ITenantContext.Use(...)`. Request resolution never produces a system context.

The alternative, letting unscoped requests see all users, was rejected because every anonymous code path would inherit that exception.

### 2. Database-enforced relationships, scope rules and unique email

| Column | References | On delete |
|---|---|---|
| `Stores.TenantId` | `Tenants` | Restrict |
| `AspNetUsers.TenantId` | `Tenants` | Restrict |
| `AspNetRoles.TenantId` | `Tenants` | Restrict |
| `RolePermissions.TenantId` | `Tenants` | Restrict |
| `RolePermissions.RoleId` | `AspNetRoles` | Cascade |
| `RolePermissions.PermissionId` | `Permissions` | Restrict |
| `RefreshTokens.UserId` | `AspNetUsers` | Cascade |

- Tenants are soft-deleted, so Restrict guards against a mistaken hard delete wiping a tenant.
- Check constraints on `AspNetUsers`, `AspNetRoles` and `RolePermissions`: scope 1 (Tenant) requires `TenantId`, scope 2 (Vendor) forbids it, and any other value (`None`, `Storefront`) is rejected.
- `EmailIndex` is unique: login looks users up by email alone, so email is unique platform-wide.
- `AuditLogs` deliberately have no foreign keys, so audit history survives deletes.

### 3. `stores.read` permission

- A new `stores.read` permission and `CanReadStores` policy guard `GET /api/tenant/stores`. TenantOwner, StoreManager and Cashier have it. `tenant.settings.manage` is kept for editing stores.
- On every startup the seeder brings the base roles of every non-deleted tenant up to date. It is add-only, so later per-tenant customisation survives.
- Base roles are identified by a new `ApplicationRole.SystemRoleKey`, unique per tenant. They are not identified by `Name`, which embeds the slug at creation, nor by `DisplayName`, which tenants may rename.

### 4. Storefront hosts resolve only under configured root domains

- `Storefront:RootDomains` lists the domains under which storefronts live. Only an exact `{slug}.{root}` resolves.
- These resolve to no tenant: bare roots, nested subdomains, lookalike or unconfigured domains, IPs, and reserved labels (`www`, `app`, `api`, `admin`).
- When roots overlap, the longest match wins. `/s/{slug}` paths are unaffected.
- The default is empty (host resolution off) in `appsettings.json` and `localhost` in Development.

## Migrations

- `AddSystemRoleKey` adds the column and a unique `(TenantId, SystemRoleKey)` index (`NULLS NOT DISTINCT`, filtered to non-null keys). It also backfills keys for previously seeded base roles.
- `IdentityIntegrity` adds the foreign keys and check constraints and makes `EmailIndex` unique. It adds no columns and changes no data.

### Pre-migration check

Before applying `IdentityIntegrity` to a database with existing data, run this read-only check. Every count must be 0; otherwise fix the rows first, or the migration will fail part-way.

```sql
select 'stores_orphan_tenant',        count(*) from "Stores" s where not exists (select 1 from "Tenants" t where t."Id"=s."TenantId");
select 'users_orphan_tenant',         count(*) from "AspNetUsers" u where u."TenantId" is not null and not exists (select 1 from "Tenants" t where t."Id"=u."TenantId");
select 'roles_orphan_tenant',         count(*) from "AspNetRoles" r where r."TenantId" is not null and not exists (select 1 from "Tenants" t where t."Id"=r."TenantId");
select 'roleperms_orphan_tenant',     count(*) from "RolePermissions" rp where rp."TenantId" is not null and not exists (select 1 from "Tenants" t where t."Id"=rp."TenantId");
select 'roleperms_orphan_role',       count(*) from "RolePermissions" rp where not exists (select 1 from "AspNetRoles" r where r."Id"=rp."RoleId");
select 'roleperms_orphan_permission', count(*) from "RolePermissions" rp where not exists (select 1 from "Permissions" p where p."Id"=rp."PermissionId");
select 'tokens_orphan_user',          count(*) from "RefreshTokens" rt where not exists (select 1 from "AspNetUsers" u where u."Id"=rt."UserId");
select 'users_bad_scope',             count(*) from "AspNetUsers" where not (("Scope"=1 and "TenantId" is not null) or ("Scope"=2 and "TenantId" is null));
select 'roles_bad_scope',             count(*) from "AspNetRoles" where not (("Scope"=1 and "TenantId" is not null) or ("Scope"=2 and "TenantId" is null));
select 'roleperms_bad_scope',         count(*) from "RolePermissions" where not (("Scope"=1 and "TenantId" is not null) or ("Scope"=2 and "TenantId" is null));
select 'duplicate_emails',            count(*) from (select "NormalizedEmail" from "AspNetUsers" where "NormalizedEmail" is not null group by 1 having count(*) > 1) d;
```

## Consequences

### Positive

- Cross-tenant reads of users and roles now require explicit, reviewable code (`IdentityLookup` or `IgnoreQueryFilters()`), not a forgotten filter.
- Integrity no longer depends on every code path being correct: orphans, scope mismatches and duplicate emails are refused by PostgreSQL.
- Store visibility follows its own permission instead of being tied to settings management.
- A storefront can no longer be reached through an arbitrary domain.

### Negative

- New code that needs a user or role outside the request's own scope must go through `IdentityLookup`, or set a context with `ForSystem`/`Use`. Calling `UserManager.FindBy*` with no context silently returns null.
- Identity's own uniqueness validators only see the current scope, so duplicate names and emails across tenants surface as database errors, not `IdentityResult` failures. The seeder checks globally to give clear errors.
- Email is unique across all tenants, so one person cannot hold separate accounts in two tenants with the same email.
- Each environment must set `Storefront:RootDomains` before subdomain storefronts work.

## Deferred

- **Permission cache invalidation.** `IPermissionService.Invalidate` has no callers yet, and the cache is per process. Wire it in when role and user management endpoints are built.

## Revisit when

- People need accounts in more than one tenant (this would change the unique-email decision).
- Custom tenant roles or role management endpoints are built (cache invalidation, and whether base-role sync should also remove permissions).
- Custom storefront domains per tenant are introduced (this goes beyond `RootDomains`).
