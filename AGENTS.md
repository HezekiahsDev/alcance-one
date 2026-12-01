# Alcance One project instructions

These are the repository ground rules. Follow them for every implementation, refactor, review, or documentation change.

## Current status

- **Phase 0 foundation is implemented and tested**: PostgreSQL/EF Core persistence, Identity with JWT and rotating refresh tokens, tenant resolution and query filters, permission-based authorization, seeding, the initial migration, and the auth/tenant/vendor/health endpoints. Everything after Phase 0 is not implemented.
- The plan in `docs/alcance-one-plan.md` describes the target system, not implemented functionality.
- Do not claim a capability exists unless there is working code, tests, and configuration for it.

## Terminology

- **Vendor** means the platform owner/operator of Alcance One, not a merchant.
- **Tenant** means a business account (subscriber) using the platform. Do not call a tenant a "customer".
- **Customer** means a tenant's buyer. Customers are tenant-owned records with optional sign-in on a separate auth scheme, never staff users (`ApplicationUser`). See `docs/decisions/0006-storefront-customers-and-buyer-accounts.md`.
- A tenant has three product surfaces: **storefront**, **POS**, and **admin**.
- A **store** is a physical or logical location inside a tenant.
- Vendor users and tenant users are separate scopes. Neither inherits the other's permissions automatically.
- Do not call a tenant merchant a vendor. Use `tenant scope` for merchant-owned data and `vendor/platform scope` for platform-owner data.
- See `docs/decisions/0002-tenant-vendor-boundaries.md`.

## Repository rules

- Use **one public monorepo**. Do not split services into separate repositories.
- Keep the modular-monolith approach for the core platform.
- Payments and AI/Automation are separate deployable services, but they live in this repo.
- Respect project boundaries:
  - domain entities/rules -> `src/AlcanceOne.Domain`
  - use cases/contracts/validators/ports -> `src/AlcanceOne.Application`
  - EF Core, Identity, external adapters -> `src/AlcanceOne.Infrastructure`
  - API/Razor Pages/host concerns -> `src/AlcanceOne.Web`
  - focused modules -> their matching `AlcanceOne.*` projects
  - tenant Angular features -> `client/pos-admin/src/app/features/tenant`
  - vendor/platform Angular features -> `client/pos-admin/src/app/features/vendor`
  - shared Angular API/auth/offline code -> `client/pos-admin/src/app/core`
- Add or update `docs/decisions/*.md` when a repository, architecture, or tooling decision changes.
- Do not edit generated files by hand. Change the source, contract, or generator configuration instead.

## Architecture rules

- Backend stack: ASP.NET Core on .NET 10, EF Core, PostgreSQL.
- Frontend stack: Angular 22 PWA with routing and SCSS; offline storage uses Dexie.js/IndexedDB.
- Solution file is `AlcanceOne.slnx`.
- Keep transactions short and local to a service. Do not introduce distributed transactions.
- Use outbox/inbox, idempotent consumers, and reconciliation jobs for cross-service consistency.
- New API contracts must be surfaced through OpenAPI and reflected in the Angular generated client workflow.
- Breaking API changes require versioning or an explicit migration plan.
- Database schema changes require an EF Core migration and a test/review of migration safety.

## Tenancy and platform rules

- Every tenant-owned table/entity must include `TenantId`.
- Enforce tenant isolation with EF Core global query filters **and** explicit application/resource checks.
- Never write a query, export, report, background job, AI action, or webhook handler that can cross tenant boundaries accidentally.
- Vendor/platform data and analytics are separate from tenant data.
- Tenant staff never inherit vendor/platform-scoped permissions.
- Vendor users never automatically receive tenant permissions.
- Vendor/platform analytics must not expose raw tenant/customer PII to tenant users.
- Tenant storefront, POS, and admin features stay inside tenant scope; the vendor platform console is a separate concern.
- Tenant impersonation, if implemented, must be explicit, time-bounded, permission-gated, and fully audited.

## Authorization rules

- Use default-deny server-side authorization.
- Permissions, not UI visibility, are the security boundary.
- Sensitive actions require explicit permissions: refunds, voids, price overrides, stock adjustments, user/role changes, storefront publish, payment settings, AI actions, entitlement changes, analytics exports, and platform operations.
- Use policy-based authorization plus resource/tenant checks.
- UI permission checks may mirror server rules, but must never replace them.

## Entitlement and billing rules

- Feature gating must go through the entitlement abstraction, planned as `IEntitlementService`.
- Do not scatter plan-name checks through business logic.
- Treat billing/subscription state as authoritative for plan access.
- Platform-wide features are not tenant-tier gated unless explicitly documented.

## Offline POS rules

- Offline-created sales must use client-generated UUIDs/idempotency keys.
- Checkout must not be blocked because stock data is stale.
- Record negative stock, price discrepancies, and sync conflicts instead of silently dropping sales.
- Sync endpoints must be idempotent and safe to retry.
- Receipt generation must work from local PWA data.

## Security and secrets

- Never commit secrets, `.env`, local appsettings, API keys, tokens, or provider credentials.
- Use `.env.example`, environment variables, local ignored files, or a secret manager.
- Webhooks from payment providers, bots, and external systems must be signature-verified.
- Audit sensitive actions: logins, permission changes, financial actions, storefront publishes, tenant settings, AI/tool actions, and sync conflicts.
- Prefer least privilege and explicit allow rules.

## Verification

Run checks appropriate to the touched area before finishing:

```bash
# .NET
dotnet restore AlcanceOne.slnx
dotnet build AlcanceOne.slnx -c Release
dotnet test AlcanceOne.slnx -c Release --no-build

# Angular
cd client/pos-admin
npm ci
npm run build

# Infrastructure
docker compose config
```

When database migrations are involved, also verify migration generation and document any destructive operation before running it.

## Change workflow

1. Read the relevant plan section, ADR, and nested `AGENTS.md` file.
2. Identify the module boundary and tenant/platform scope.
3. Make the smallest coherent change.
4. Update tests and documentation in the same change.
5. Run verification for the touched area.
6. Report what changed, what was verified, and what still needs a decision.
