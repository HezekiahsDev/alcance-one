---
name: Alcance One Conventions
description: Use when making or reviewing any change in the Alcance One monorepo to enforce architecture, multi-tenancy, security, documentation, and verification ground rules.
---

# Alcance One conventions

Use this skill for implementation, refactoring, review, onboarding, and documentation work in this repository.

## Workflow

1. Read the root `AGENTS.md`.
2. Read the nested `AGENTS.md` for the touched area:
   - `src/AGENTS.md` for backend changes
   - `client/AGENTS.md` for Angular changes
   - `docs/AGENTS.md` for documentation changes
3. Read the relevant section of `docs/alcance-one-plan.md` and any matching ADR in `docs/decisions/`.
4. State whether the change is foundation, product workflow, infrastructure, documentation, or tooling.
5. Identify the module boundary and whether the change is tenant-scoped or vendor/platform-scoped before editing.
6. Make the smallest coherent change and update tests plus docs in the same change.
7. Run verification for the touched area.
8. Report what changed, what was verified, and which decisions remain open.

## Architecture checklist

- Keep the core as a modular monolith; keep Payments and AI/Automation as separate deployables in the same monorepo.
- Put domain rules in `Domain`, use cases/contracts in `Application`, adapters in `Infrastructure`, and hosting concerns in `Web`.
- Do not add a separate frontend Node backend.
- Do not hand-edit generated API clients; update the contract/generator source.
- Do not introduce distributed transactions; use idempotency, outbox/inbox, and reconciliation.
- Breaking API changes require versioning or a documented migration path.

## Tenancy and platform checklist

- Vendor means the platform owner/operator. Tenant means a business/customer using the platform. Never call a tenant merchant a vendor.
- A tenant has storefront, POS, and admin surfaces. The public storefront is Razor Pages in `AlcanceOne.Web`; POS/admin are the Angular PWA.
- In Angular, keep tenant features in `features/tenant` and vendor/platform console screens in `features/vendor`.
- Every tenant-owned entity must carry `TenantId`; vendor/platform-only records must not be treated as tenant-owned.
- Enforce tenant isolation with EF Core global query filters and explicit application/resource checks.
- Check queries, exports, reports, background jobs, webhook handlers, AI actions, and analytics for tenant leakage.
- Keep vendor/platform analytics and platform-console tools separate from tenant features.
- Tenant staff must never inherit vendor/platform permissions; vendor users must not automatically receive tenant permissions.

## Security checklist

- Authorization is server-side and default-deny.
- UI permission checks are for UX only, never for protection.
- Sensitive actions require explicit permissions.
- Webhooks require signature verification.
- No secrets in source control or frontend bundles.
- Sensitive actions require audit entries.

## Entitlement checklist

- Route feature gating through the entitlement abstraction, planned as `IEntitlementService`.
- Do not hardcode plan names in business logic.
- Treat billing/subscription state as authoritative where billing applies.

## Offline POS checklist

- Offline sales use client-generated UUIDs/idempotency keys.
- Sync endpoints are safe to retry.
- Checkout is not blocked by stale stock.
- Conflicts and price deltas are recorded, not silently discarded.

## Verification checklist

Run the commands relevant to the change:

```bash
dotnet restore AlcanceOne.slnx
dotnet build AlcanceOne.slnx -c Release
dotnet test AlcanceOne.slnx -c Release --no-build
```

```bash
cd client/pos-admin
npm ci
npm run build
```

```bash
docker compose config
```

For database changes, add an EF Core migration and review it for safety before applying it.
