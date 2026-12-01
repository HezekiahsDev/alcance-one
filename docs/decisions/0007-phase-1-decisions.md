# ADR 0007 — Phase 1 Decisions

## Status

Accepted

## Context

Phase 1 (Admin & Catalog MVP) builds the first Angular admin UI and the tenant onboarding, catalog, inventory, media, import and notification foundations. Several open questions in the main plan (§12: decisions 2, 9, 14, 15, 17 and 20) had to be settled first, along with choices the plan did not cover: the UI library, the variant model, and how price and stock work across stores. The implementation sequence is in [the Phase 1 plan](../phase-1-admin-catalog-plan.md).

## Decision

### 1. Angular Material for the admin/POS PWA

Angular Material is the component library. It is maintained by the Angular team and tracks Angular releases, which keeps upgrades on Angular 22 low-risk, and it includes accessible tables, forms and dialogs.

### 2. Generated API client from a build-time OpenAPI document

`AlcanceOne.Web` emits its OpenAPI document at build time, and the Angular client in `core/api/generated` is generated from it. CI regenerates the client and fails on any difference, so the client cannot drift from the API. This puts into practice the AGENTS.md rule that API calls use the generated client.

### 3. Vendor-created tenants with an owner invite (plan decision 15)

There is no public signup in Phase 1. A vendor admin creates the tenant and invites the owner by email; the owner accepts, sets a password, and runs the setup wizard. Invitation tokens are random, stored only as a hash, single use, revocable, and expire after 7 days. Self-serve signup can come later, with abuse controls and a trial plan.

### 4. Base roles only (plan decision 9)

Owners assign each staff member one of TenantOwner, StoreManager or Cashier. There is no role editor yet; the schema already supports custom roles (ADR 0003). Changing a role or deactivating a user invalidates that user's permission cache, which closes the item deferred in ADR 0005.

### 5. Country presets, adapted to location (plan decision 17)

- Presets ship for Nigeria, Ghana, Kenya, South Africa, the United States and the United Kingdom. Each sets the currency, default tax rates, whether prices include tax, the timezone and the locale.
- The setup wizard pre-selects a preset from the browser's timezone and locale, so no IP geolocation service is needed. Every field stays editable, and any other country can be configured manually.
- **Presets are data, not code constants.** Each tax rate is checked against an official source when the preset is built, and carries a `VerifiedOn` date. Tax rates change; Ghana's levies in particular.
- Locale controls number, date and currency formatting. The UI is in English only in Phase 1.

### 6. One currency per tenant, shared price, per-store stock (plan decision 2)

A tenant can have several stores from the start. The catalog and its prices are tenant-wide, and stock is tracked per store and variant. Because prices are tenant-wide, every store uses the tenant currency in Phase 1. Per-store prices, and stores with different currencies, are later additions that need no redesign.

### 7. Products with option axes and variants

A product defines option axes (for example Size and Colour), and each combination is a variant with its own SKU, price, cost and tax rate. A simple product has one default variant, so the POS, stock and order lines always refer to a variant. SKUs are unique per tenant.

**Barcodes:**
- A variant can have several barcodes (manufacturer, supplier, internal), each unique per tenant.
- Items without a barcode get an internal EAN-13 from the GS1 restricted-circulation range (prefix 20–29).
- Several codes per variant also lets invoice scanning match a supplier's codes later (main plan §14).

**Stock movements** record their source document and an optional batch number and expiry date from the start, so batch tracking and invoice scanning can be added later without a data migration.

### 8. Provider-neutral storage and email (plan decisions 14 and 20, in part)

Media goes to S3-compatible object storage behind `IBlobStorage`, and email goes out over SMTP behind `IEmailSender`. Locally these are MinIO and Mailpit in Docker Compose. Production can use any S3-compatible store (AWS S3, Cloudflare R2, DigitalOcean Spaces) and any SMTP provider. Email is the only notification channel in Phase 1. Background delivery uses a database outbox and an in-process worker, with no queue infrastructure.

### 9. Customer import moves to Phase 2

The main plan listed product **and customer** import in Phase 1, but ADR 0006 introduces the `Customer` entity in Phase 2. Phase 1 imports and exports products; customer import ships with the `Customer` entity.

## Consequences

### Positive

- The admin UI rests on a supported component library and a client that cannot drift from the API.
- No public signup surface to secure in Phase 1.
- Country presets get tenants started quickly in the target markets without hard-coding any one country.
- Storage and email avoid cloud lock-in, and local development needs only Docker Compose.

### Negative

- Vendor staff are involved in every new tenant until self-serve signup exists.
- Tenants that need different permission sets per staff member must wait for custom roles.
- Preset tax data needs ongoing maintenance as rates change.
- A tenant cannot run stores in different currencies until per-store pricing exists.
- The in-process outbox worker and per-process permission cache assume a single API instance. Running several instances needs a shared cache and a worker lease.

## Revisit when

- Running more than one API instance (shared permission cache, outbox worker coordination).
- Self-serve signup, custom roles, per-store pricing or multi-currency tenants are scheduled.
- A tenant operates in a country without a preset often enough to justify adding one.
