# Phase 1 Admin & Catalog Implementation Plan

> **Status: In progress.** Slice 1 is done. Decisions are recorded in [ADR 0007](decisions/0007-phase-1-decisions.md), and slice 1's in [ADR 0008](decisions/0008-browser-session-and-api-contract.md). Work is delivered as the slices below, one pull request each, in order.

This document turns the Phase 1 section of [the main plan](alcance-one-plan.md) into a concrete implementation sequence. It builds on the Phase 0 foundation (ADRs 0003–0005) and the customer design in ADR 0006.

## Goals

By the end of Phase 1:

1. A vendor admin can create a tenant and invite its owner by email.
2. The owner can accept the invite, set a password, and run a setup wizard: business details, a country preset, currency, tax, timezone, locale, and the first store.
3. The owner can manage stores and invite staff into the base roles (TenantOwner, StoreManager, Cashier).
4. Staff can manage a catalog of categories, products with option axes and variants, tenant-wide prices, and per-store stock.
5. Product images and logos upload to object storage.
6. Products can be imported from CSV (with a validation preview) and exported.
7. The system sends email notifications (invites, low stock) through templates, with a delivery log and retries.
8. Every API contract is in OpenAPI, and the Angular admin uses a generated client.

## Non-goals for this phase

- POS sale flow, offline sync, Dexie data (Phase 2)
- `Customer` records and customer import (Phase 2, per ADR 0006)
- Public storefront, checkout, buyer accounts (Phase 3)
- Self-serve tenant signup (ADR 0007)
- Custom roles or a role editor (ADR 0007)
- Per-store prices, promotions, multi-currency within a tenant
- SMS, push or WhatsApp notifications (email only)
- UI translations (English UI; locale affects number, date and currency formatting only)

## Key decisions

| Topic | Decision |
|---|---|
| UI library | Angular Material on Angular 22 |
| API client | Build-time OpenAPI document from `AlcanceOne.Web`; generated Angular client in `core/api/generated`; CI fails if the generated client is stale |
| Onboarding | Vendor creates the tenant and invites the owner; no public signup |
| Roles | Base roles only; owners assign one base role per staff member |
| Market | Country presets (NG, GH, KE, ZA, US, GB), pre-selected from the browser's timezone and locale, every field editable; manual setup for any other country |
| Currency | One currency per tenant in Phase 1; every store uses the tenant currency (prices are tenant-wide) |
| Money | `numeric(19,4)` in the database, `decimal` in .NET; rounding to the currency's minor units at display and total time |
| Catalog | Option axes plus variants; a simple product has one default variant; SKU and barcode unique per tenant |
| Stock | Per store and variant, derived from an append-only stock movement ledger |
| Storage | S3-compatible object storage behind `IBlobStorage`; MinIO locally |
| Email | SMTP behind `IEmailSender`; Mailpit locally |
| Background work | In-process hosted worker over a database outbox; no extra infrastructure |

## Slices

Each slice is one PR: code, tests, docs and migration together, with the same verification as Phase 0.

### Slice 1 — Angular foundation and API client ✅

Done. The refresh token is an HttpOnly cookie; `ng-openapi-gen` 1.1 works with Angular 22; see [ADR 0008](decisions/0008-browser-session-and-api-contract.md).

Backend:
- Generate the OpenAPI document at build time (`Microsoft.Extensions.ApiDescription.Server`).
- Give every existing endpoint typed responses and error codes so the document is complete.

Angular:
- Add Angular Material and a theme.
- App shell with two separate areas: tenant admin (`features/tenant`) and vendor console (`features/vendor`).
- Login page, and token handling in `core/auth`:
  - access token in memory
  - refresh token in storage (decide which in this slice, and document the XSS trade-off)
  - **one refresh at a time**: concurrent 401s wait on a single refresh. ADR 0004 revokes the token family on a parallel refresh.
- Route guards by scope and permission. These are for the user experience only; the server remains the security boundary.

Client generation:
- Evaluate `ng-openapi-gen` against Angular 22 first. If it doesn't fit, use `openapi-typescript` with a small typed `HttpClient` wrapper.
- Add an `npm run api:generate` script, and a CI step that regenerates the client and fails on any diff.

Acceptance:
- A tenant owner logs in and sees the tenant admin area; a vendor admin logs in and sees the vendor console.
- An expired access token refreshes transparently, and parallel requests trigger exactly one refresh.
- The generated client builds, and CI catches a stale client.

### Slice 2 — Platform infrastructure: storage, email, outbox

Abstractions:
- `IBlobStorage` with an S3-compatible implementation (MinIO locally).
- `IEmailSender` with an SMTP implementation (Mailpit locally).
- Both are configured per environment, and their secrets never go in source control.

Media:
- `MediaAsset` (tenant-owned).
- Upload rules: allow-listed content types, sniffed rather than trusted from the client; a size limit; tenant-scoped object keys; no public listing.
- A quota hook (`IStorageQuota`) that reports usage. It does not enforce limits until entitlements exist.

Notifications:
- `NotificationTemplate`: platform defaults, with tenant overrides later.
- `Notification`: the delivery log.
- An outbox table and an in-process worker: retries with backoff, a dead-letter status, idempotent per notification.

Docker Compose gains `minio` and `mailpit` services, and `.env.example` documents their settings.

Acceptance:
- An upload stores the object and records a `MediaAsset` for the right tenant, and another tenant cannot read it.
- A queued email is delivered to Mailpit, retried after a simulated failure, and marked failed after the retry limit.

### Slice 3 — Tenant onboarding

Vendor console:
- Create a tenant: name and slug. Requires `platform.tenants.manage`.
- Invite its owner by email.

Invitations:
- Random token, stored only as a hash; expires after 7 days; single use; revocable.
- Accepting the invite creates the owner (`TenantOwner`) with a password.
- Staff email stays unique platform-wide (ADR 0005), so inviting an address already used elsewhere fails with a clear message.

Setup wizard:
- Business details.
- Country preset, pre-selected from the browser's timezone and locale.
- Currency, tax mode (prices including or excluding tax), tax rates, timezone, locale.
- The first store.

New data:
- `TenantSettings`: currency, locale, timezone, tax mode.
- `TaxRate`: name, percentage, and default or not.
- `InvoiceSequence`: per store, with a prefix and padded number, and gap-free allocation inside the sale transaction.
- Country presets as seed data. **Every rate is checked against an official source and recorded with a `VerifiedOn` date.** Ghana's levies in particular change often.

Store currency must equal the tenant currency; this is enforced in code and by a check.

Acceptance:
- Vendor creates a tenant → the owner receives an email in Mailpit → accepts it → completes the wizard → lands in the admin area with one configured store.

### Slice 4 — Stores and staff management

- Store create, edit and archive. Archiving instead of deleting keeps history.
- Staff:
  - list staff and invite them to a base role
  - change a staff member's role
  - deactivate or reactivate staff
- Changing roles or deactivating calls `IPermissionService.Invalidate`. This is the deferred item from ADR 0005; the cache is per process, so a single instance is assumed until a shared cache exists.
- Deactivating revokes all of that user's refresh tokens.
- Guardrail: a tenant always keeps at least one active owner.
- All of these actions are audited.

Acceptance:
- A store manager without `users.manage` cannot invite staff (server returns 403, and the UI hides the action).
- A demoted user loses access on their next request.
- A deactivated user cannot refresh.

### Slice 5 — Catalog

- `Category`: tenant-owned, a tree with a depth limit.
- `Product`, `ProductOption`, `ProductOptionValue`, `ProductVariant`:
  - variants are generated from option combinations, and can be edited or disabled individually
  - each variant has a SKU (unique per tenant), an optional barcode (unique per tenant), a price, an optional cost, and a tax rate
- Product images through `MediaAsset`. Products are active or archived, never hard-deleted once referenced.
- Permissions: `catalog.read` and `catalog.manage`.

Acceptance:
- Create a product with Size × Colour; it generates the variants, each priced in the tenant currency.
- A duplicate SKU or barcode in the same tenant is refused (by both validation and a database index), but is allowed in another tenant.

### Slice 6 — Inventory basics

- `StockMovement`: an append-only ledger per store and variant, recording the reason and the user. `StockLevel` (on hand) is a projection updated in the same transaction.
- Manual adjustments with a reason (`inventory.adjust`), and a stock view per store (`inventory.read`).
- A low-stock threshold per variant per store. Crossing it queues a notification (slice 2).
- Stock can go negative but is flagged, not blocked. Plan decision 6 is settled for offline sales in Phase 2; admin adjustments follow the same rule.

Acceptance:
- Adjustments update on-hand and the ledger atomically; concurrent adjustments to the same variant don't lose updates.
- Crossing the threshold sends one low-stock email, not one per adjustment.

### Slice 7 — Product import and export

- CSV import:
  1. upload
  2. validation preview, with errors per row (missing fields, duplicate SKU or barcode, unknown category or tax rate)
  3. apply as a background job
- Applying is idempotent: SKU is the upsert key, and re-running the same file changes nothing. Imports are audited.
- CSV export of products and variants. Bulk export is audited, with the same rules as `analytics.export`.
- A downloadable template matching the import format.

Acceptance:
- A 5,000-row file previews and imports within a few seconds of work and doesn't block requests.
- Re-importing the same file is a no-op, and errors leave no partial rows.

### Slice 8 — Notification preferences and Phase 1 close-out

- Per-user notification preferences, by event type and channel (email only for now). Required system emails such as invites ignore preferences.
- Run each exit criterion end to end, add an integration test per criterion, and update the README milestone and the main plan.

## Cross-cutting rules

- Every new tenant-owned table gets `TenantId`, a query filter, foreign keys to `Tenants` (Restrict), and isolation tests, following ADR 0005.
- Every endpoint has a policy. New permissions use the existing keys where they exist (`catalog.*`, `inventory.*`, `users.manage`, `tenant.settings.manage`); stores keep `stores.read`, and store edits use `tenant.settings.manage`.
- Every sensitive action is audited: invites, role changes, deactivation, stock adjustments, imports and exports, and settings changes.
- Each migration is reviewed for safety. Run the ADR 0005 pre-check pattern when constraints are added to tables that hold data.

## Verification

The same as Phase 0, plus the generated-client check:

```bash
dotnet build AlcanceOne.slnx -c Release
dotnet test AlcanceOne.slnx -c Release --no-build
dotnet ef migrations has-pending-model-changes --project src/AlcanceOne.Infrastructure --startup-project src/AlcanceOne.Web

cd client/pos-admin
npm ci
npm run api:generate && git diff --exit-code src/app/core/api/generated
npm run build
npm test
```

## Phase 1 exit criteria

From the main plan, using the decisions above:

- A vendor creates a tenant, and the owner onboards through the invite and the setup wizard.
- The owner configures stores, currency, tax and timezone from a country preset.
- The owner invites staff into base roles, and permissions take effect immediately.
- Staff manage the catalog (categories, products, options, variants, prices) and per-store stock.
- Images upload to object storage, scoped to the tenant.
- Products import from CSV with a preview, and export again.
- Invite and low-stock emails are delivered, logged and retried.
- The Angular admin uses only the generated API client, and CI enforces that it is current.

## Moved or deferred

- **Customer import:** moves to Phase 2 with the `Customer` entity (ADR 0006). The main plan listed it in Phase 1.
- **CI security scanning and backup/DR decisions:** recommended for Phase 0/1 in main plan §13.3. They are not part of these slices; track them separately.
