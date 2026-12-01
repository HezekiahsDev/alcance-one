# ADR 0006 — Storefront Customers and Buyer Accounts

## Status

Accepted

## Context

The plan has a Customers module in Phase 2 ("customer profiles, purchase history across channels") and online ordering in Phase 3. `Order` already references a `CustomerId`. But the plan never defined who a customer is, whether buyers can sign in, or how the store manages them.

Phase 0 only models staff. `ApplicationUser` is for tenant staff and vendor users. Since ADR 0005:
- the database allows only those two scopes
- email is unique platform-wide
- the user query filter lets tenant staff see their tenant's users

So buyers cannot simply be added as tenant-scoped `ApplicationUser`s. They would count as staff (passing `TenantAccess`, seeing the staff list). Only permission checks would separate a stranger who signed up online from the admin API. And a person could not buy from two stores with one email.

The word "customer" is also ambiguous. Earlier documents describe a tenant as a "business/customer account", which is the same problem ADR 0002 solved for "vendor".

## Decision

### 1. Terminology

- **Customer (buyer)** means a person who buys from a tenant: in store, on the storefront, or through a chat channel. A customer belongs to exactly one tenant.
- A **tenant** is a business account on the platform. Do not call a tenant a "customer" in code, UI or documents; use "tenant" or "subscriber".
- A **customer account** is the optional sign-in attached to a customer record. A customer without an account is a **guest**.

### 2. Customers are tenant-owned records, never `ApplicationUser`

- A `Customer` entity carries a `TenantId` and has a tenant query filter, like `Store`.
- Buyers never appear in `AspNetUsers`. `UserScope` and its check constraints are unchanged.
- Each tenant has one customer record per person across all channels (in store, storefront, chat). Records are matched by verified email (later, verified phone).
- Guest checkout and POS sales create or update the record. Unverified contact details are stored but do not prove who the person is.

### 3. Separate per tenant

- The same person buying from two tenants is two unrelated customer records, each with its own sign-in.
- Email is unique **per tenant** among customers, `(TenantId, NormalizedEmail)`, unlike staff email, which is platform-wide (ADR 0005).
- Tenants never see each other's customers. No cross-tenant buyer identity exists.

### 4. Guest checkout plus optional accounts

- Checkout never requires an account.
- A buyer may create or use an account to see order history and saved details.
- Proving ownership of an email claims the existing customer record and its past guest orders. Proof is either a one-time code, or a sign-in provider that asserts the email is verified. Order history is never shown on the basis of an email that was typed but not verified.

### 5. Sign-in methods: password, one-time code, Google, Apple

Buyers can use any of the four. All of them sign in to the same customer record.

| Method | Rules |
|---|---|
| **Email + password** | Hashed with ASP.NET Core's `PasswordHasher`. Lockout and per-IP/per-email rate limits match staff (ADR 0004). Password reset goes through a one-time code. |
| **One-time code** | 6 digits, hashed at rest, expires after 10 minutes, single use, at most 5 attempts, rate-limited per email and IP. Email first; phone/WhatsApp later via the Notifications module. |
| **Google** | Links when Google asserts `email_verified`. Matched by Google subject id, not by email, after the first link. |
| **Apple** | Same as Google, by Apple subject id. "Hide my email" relay addresses are accepted as the account email. Apple sends the buyer's name only on first sign-in, so store it then. |

**Linking.** A provider sign-in whose verified email matches an existing customer links to that customer. Without a verified email, the buyer must confirm with a one-time code before linking. This prevents account takeover through an unverified address.

**Platform-wide OAuth apps.** Google and Apple redirect only to callback URLs registered exactly in advance; neither accepts wildcards. Per-tenant subdomains (`{slug}.{root}`, ADR 0005) and `/s/{slug}` paths therefore cannot each have their own callback. So:

- One vendor-owned Google client and one Apple Services ID serve all tenants. The consent screen shows the platform name, not the tenant's. Per-tenant OAuth apps are a later option.
- All social sign-ins return to a single platform **auth host** (for example `auth.{root}`). The flow:
  1. The storefront sends the buyer to the auth host with a signed state: tenant id, return URL, nonce, PKCE.
  2. The provider calls back to the auth host, which validates the state.
  3. The auth host issues a **single-use, tenant-bound handoff code** that expires in 60 seconds, and redirects to the tenant's storefront.
  4. The storefront redeems the code server-side and starts its own session.
- Return URLs are checked against the tenant's own storefront origins, to prevent open redirects.

### 6. Buyer sessions are a separate authentication scheme

- The storefront (Razor Pages) uses a dedicated `Customer` cookie scheme. It never shares the staff JWT scheme.
  - A buyer principal has no `UserScope` claim, so it can never satisfy a staff policy.
  - Staff tokens are never accepted on buyer endpoints.
- The cookie is host-only (no `Domain` attribute), so it is never sent to another tenant's subdomain. On path-based storefronts it is limited to `Path=/s/{slug}`.
- The cookie carries the customer's `TenantId`, which is checked against the resolved tenant on every request. On a mismatch the buyer is signed out.
- A signed-in buyer's request resolves to the `Storefront` scope plus a `CustomerId` (a new `ITenantContext` field). Buyer-facing queries are limited to that customer: the customer query filter admits a `Storefront` request only for its own `CustomerId`.
- A future buyer mobile app or SPA would use a separate token audience, never the staff one.

### 7. Store staff manage customers through permissions

| Permission | TenantOwner | StoreManager | Cashier |
|---|---|---|---|
| `customers.read`: look up, view profile and order history, attach to a sale | Yes | Yes | Yes |
| `customers.manage`: edit details, merge duplicates, disable or enable an account | Yes | Yes | No |
| `customers.export`: bulk export of customer personal data | Yes | No | No |

- Staff never see or set credentials: no password hashes, codes or provider subject ids in any staff API. Staff can disable an account (which ends its sessions) but cannot sign in as a buyer.
- Existing tenants receive the new permissions automatically through the base-role sync added in ADR 0005.
- Exports and account disable/enable are audited.

## Data model (initial)

| Entity | Key fields |
|---|---|
| `Customer` | Id, TenantId, FirstName, LastName, Email, NormalizedEmail, EmailVerifiedAt, Phone, NormalizedPhone, PhoneVerifiedAt, Source (InStore/Online/Chat/Import), Status (Active/Disabled), CreatedAtUtc, UpdatedAtUtc, IsDeleted. Unique (TenantId, NormalizedEmail) and (TenantId, NormalizedPhone) where not null. |
| `CustomerCredential` | CustomerId (PK, FK cascade), TenantId, PasswordHash (nullable), SecurityStamp, AccessFailedCount, LockoutEndUtc, PasswordChangedAtUtc |
| `CustomerExternalLogin` | Id, TenantId, CustomerId (FK cascade), Provider (Google/Apple), ProviderSubject, ProviderEmail. Unique (TenantId, Provider, ProviderSubject). |
| `CustomerOneTimeCode` | Id, TenantId, NormalizedTarget, Purpose (SignIn/VerifyEmail/PasswordReset/LinkProvider), CodeHash, ExpiresAtUtc, Attempts, ConsumedAtUtc |
| `Order` (change) | CustomerId stays nullable for walk-in POS sales. Orders also snapshot the contact details used at checkout. |

All of these tables are tenant-owned. They get `TenantId`, query filters, and foreign keys to `Tenants` (Restrict), as in ADR 0005.

## Phasing

- **Phase 2:**
  - `Customer` entity, filters and permissions.
  - Admin customer list, detail and edit.
  - POS attaches or creates a customer on a sale, using the planned Dexie `customers` table offline.
- **Phase 3:**
  - Guest checkout creates or updates the customer record.
  - Buyer accounts with password and email one-time code.
  - Google and Apple through the auth host.
  - Order history for signed-in buyers, and claiming guest orders after email verification.
- **Later:**
  - Phone/WhatsApp one-time codes, with the Notifications and AI channels.
  - Per-tenant OAuth apps.
  - Custom storefront domains (the auth host design already supports them).

## Consequences

### Positive

- Buyers can never become staff by accident: separate table, separate scheme, no `UserScope`.
- The store manages its buyers with the same permission and filter model as other tenant data.
- One person can buy from many stores without the stores sharing data.
- Low-friction checkout, with accounts available for repeat buyers.

### Negative

- Two authentication systems to build and secure (staff and buyer), each with its own lockout, rate limiting and reset flows.
- Social sign-in needs the auth host, a handoff-code exchange, and vendor-owned Google and Apple registrations. Apple needs a paid developer account. Emailing Apple relay addresses requires registering the sending domains with Apple.
- One-time codes and email verification depend on the Notifications module (email provider) being ready by Phase 3.
- A buyer with accounts at several stores manages several sign-ins.

## Open questions

- **Data subject requests:** erasure or anonymisation of a customer, and retention of order data afterwards (plan decision 21).
- **Marketing consent:** recording and honouring it, with Loyalty and Marketing (Phase 4+).
- **Phone codes:** SMS/WhatsApp provider and cost.
- **Duplicate customers:** merge rules for two records that turn out to be the same person (`customers.manage` covers the permission, not the rules).
