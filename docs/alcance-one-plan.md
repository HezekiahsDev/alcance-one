# Alcance One — Project Plan

## 1. Vision & Scope

**Alcance One** is a multi-tenant retail platform for small businesses, combining:

- **POS (offline-capable PWA)** — in-store checkout, cash/card sales, receipts, and shift-aware operations.
- **Payments** — provider integrations (including Payvessel and SafeHaven) with webhook verification, reconciliation, and reliable posting to orders.
- **Admin Dashboard** — catalog, inventory, customers, staff, store settings, and reports.
- **Public Storefront** — SEO-friendly product browsing and ordering per store/tenant.
- **Unified Order Management** — tenants manage both in-store and online orders from one system, with shared customers, inventory, and reporting.
- **Support & Helpdesk** — tenant-facing support tickets and platform support tooling, with future customer-facing support channels.
- **AI & Automation** — future/phase-based AI-assisted order taking through WhatsApp/Telegram/web chat, plus workflow automations for support, inventory, reporting, and notifications.
- **Analytics & BI** — comprehensive dashboards for tenant users (their own stores/channels/staff) and vendor/platform users (cross-tenant health/adoption/revenue), covering sales, orders, inventory, customers, payments, staff, support, and AI performance, with exports and scheduled reports.

**Initial target user:** small retailers with intermittent connectivity, one or more registers, and a need for a simple online presence.

## 1A. Terminology & Scope Boundaries

Use these terms consistently in code, documentation, UI labels, and permissions:

| Term | Meaning | Owns / Controls |
|---|---|---|
| **Vendor** | The platform owner/operator of Alcance One | Platform, plans/entitlements, global settings, tenant lifecycle, platform analytics, platform support tooling |
| **Tenant** | A business account (subscriber) on the platform | Stores, catalog, staff, customers, orders, storefront, POS operations, admin settings, tenant analytics |
| **Store** | A physical or logical location inside a tenant | Local stock, registers, shifts, store-level settings |
| **Tenant user** | Tenant owner, manager, cashier, or permitted staff member | Only the tenant they belong to, with explicitly granted permissions |
| **Vendor user** | Platform operator or support/admin user | Vendor/platform scope only, with explicitly granted vendor permissions |
| **Customer (buyer)** | A person who buys from one tenant, in store, online, or via chat | Only their own profile and orders with that tenant; never staff, never a platform user |
| **Customer account** | Optional sign-in attached to a customer record (a customer without one is a guest) | Order history and saved details at that one tenant |

A tenant has three product surfaces:

1. **Storefront** — public, tenant-branded, SEO-friendly product browsing and ordering.
2. **POS** — offline-capable PWA for in-store checkout.
3. **Admin** — tenant dashboard for catalog, inventory, staff, orders, settings, and reports.

The vendor has a separate platform-console concern. Vendor users must never be treated as tenant merchants, and tenant users must never inherit vendor/platform access automatically. See [ADR 0002](decisions/0002-tenant-vendor-boundaries.md).

"Customer" always means a tenant's buyer. Never call a tenant a customer in code, UI, or documents. Buyers are tenant-owned `Customer` records, never staff users. See [ADR 0006](decisions/0006-storefront-customers-and-buyer-accounts.md).

## 2. Recommended Architecture

| Layer | Technology | Responsibility |
|---|---|---|
| Backend API | ASP.NET Core Web API (.NET 10) | Auth, tenancy, catalog, inventory, sales, sync, reporting; orchestrates payments |
| Payments Service | ASP.NET Core microservice | Payvessel/SafeHaven integrations, payment intents/charges, webhook ingestion, reconciliation, provider status; owns payment-provider state |
| AI & Automation Service | ASP.NET Core microservice | WhatsApp/Telegram/web bots, LLM orchestration, order parsing/confirmation, support assistants, scheduled automations, notification delivery |
| Analytics & Reporting | ASP.NET Core module + PostgreSQL read models | KPI dashboards, aggregation jobs, materialized views, exports, scheduled reports; future read replica/warehouse if needed |
| POS + Admin | Angular PWA + Dexie.js (IndexedDB) | Offline-first POS, admin UI, background sync, service worker |
| Public Storefront | ASP.NET Core Razor Pages | SEO-friendly store pages, product/catalog browsing, checkout entry |
| Database | PostgreSQL + EF Core | Primary data store; JSONB for flexible attributes/variants where useful |
| API client generation | NSwag / OpenAPI | Generate typed Angular services/DTOs from .NET API |
| Background jobs | .NET Worker/Hosted Services (Hangfire/Quartz later if needed) | Sync reconciliation, payment webhook/reconciliation jobs, reports, notifications |
| Billing & Subscriptions | ASP.NET Core module | Trials, invoices, plan changes, usage overages, dunning, tenant billing history |
| Notifications | ASP.NET Core module/provider abstraction | Email/SMS/push/WhatsApp templates, preferences, delivery logs, retries |
| Media/Blob Storage | Object storage + CDN | Product images, logos, receipts, exports, thumbnails, upload validation |
| Search | PostgreSQL full-text initially | Admin and storefront search, faceted filters, ranking, search analytics |

**Guiding principle:** modular monolith first for the core platform. Payments and AI/Automation integrations are intentional exceptions and may be deployed as dedicated microservices because provider/webhook traffic, credentials, model/provider traffic, and reliability needs differ from core transactional workflows.

## 2A. Payments Architecture

- **Payments microservice:** separate ASP.NET Core service responsible for Payvessel/SafeHaven integration, provider credentials, webhook endpoints, provider-side state, retries, and reconciliation.
- **Core platform contract:** the main API creates payment requests/intents via internal API/gRPC/message contract and records optimistic payment state on the `Order`; the Payments service reports status via callbacks/webhooks/events.
- **Supported providers:** design a provider abstraction so Payvessel, SafeHaven, and future providers implement the same internal interface (`InitiatePayment`, `Verify/Webhook`, `Refund`, `Reconcile`).
- **Security:** provider secrets stay in the Payments service; webhook signatures/timestamps verified; webhook endpoints rate-limited and replay-protected.
- **Idempotency:** all payment initiation, webhook handling, refund, and status update operations use idempotency keys (order ID + payment attempt ID + provider reference).
- **Data ownership:** Payments service owns provider-specific payment state; core platform owns business-facing `Payment`/`Order` records. Avoid two services writing the same tables.
- **Reliability:** outbox/inbox pattern for cross-service events; retry with backoff; dead-letter/reconciliation queue for unresolved provider states.

### Database Transactions

- Use **short local ACID transactions** in each service for changes that must succeed together.
- Core platform transaction examples:
  - Create `Order` + `OrderLine`s + initial `Payment` record + `StockMovement` reservation.
  - Apply confirmed payment to `Order` status + update `Payment` status + write audit log.
  - Sync offline sale: create `Order` + lines + payment(s) + stock movements + sync receipt in one transaction.
- Payments service transaction examples:
  - Record payment intent + idempotency key + provider reference.
  - Record verified webhook + update provider payment state + outbox event.
- **Cross-service consistency:** do not use distributed transactions. Use eventual consistency with outbox/inbox, idempotent consumers, and reconciliation jobs.
- **Concurrency/locking:** use PostgreSQL row locks (`SELECT ... FOR UPDATE`) or EF Core concurrency tokens for stock updates and order status transitions to prevent double-fulfillment/double-refund.

## 2B. AI & Automation Architecture

- **AI/Automation microservice:** separate ASP.NET Core service for bot channels (WhatsApp, Telegram, web chat), LLM orchestration, tool calling, scheduled jobs, and notification delivery.
- **Channel adapters:** provider-specific adapters for WhatsApp Business Cloud API, Telegram Bot API, and future channels (Instagram, SMS, email, web widget) share a common internal conversation contract.
- **Order taking flow:** user sends free-text or structured order -> bot resolves tenant/store/customer -> AI parses items/quantities -> service queries catalog/prices/stock from core API -> proposes cart -> explicit customer confirmation -> create order in core platform -> payment link/invoice via payments service -> order status updates back to chat.
- **Safety rules:** AI must not finalize orders, apply discounts, override prices, refund, or alter inventory without explicit configured permission and customer confirmation; low-confidence parsing routes to human/tenant staff.
- **Human handoff:** conversations can be assigned to tenant staff via Support/Helpdesk when AI confidence is low or a customer requests help.
- **Automation use cases:** abandoned cart reminders, low-stock alerts, order/payment status notifications, delivery/pickup reminders, review requests, daily sales summaries, report summaries, and support ticket drafting/routing.
- **Tenant configuration:** each tenant can enable/disable channels, set bot persona/language, working hours, escalation rules, automation rules, and feature permissions via entitlements.
- **Data ownership:** AI service owns conversation/message state and prompt/tool-run logs; core platform remains source of truth for products, prices, customers, orders, payments, and inventory.
- **Model provider abstraction:** support multiple providers/models behind an `IAiProvider` interface; contrast model/provider per task (parsing vs summarization vs support) and keep prompts/templates versioned.
- **Reliability:** idempotent message handling, retry with backoff, outbox/inbox for events to/from core, dead-letter queue for failed automations, and audit logs for AI actions.
- **Security/privacy:** tenant-scoped conversations, PII minimization, secret management for channel/API credentials, webhook signature validation, rate limits, abuse detection, and opt-in/opt-out handling.
- **Cost control:** per-tenant usage quotas via Plans & Entitlements, token/cost tracking, caching for repeated catalog prompts, and cheaper models for simple classification tasks.

## 2C. Analytics & BI Architecture

- **Analytics scopes:** 
  - **Tenant scope:** tenant owners and permitted tenant staff see analytics only for their tenant, with optional filters by store, channel, staff, category, and customer segment.
  - **Vendor/platform scope:** vendor users with `platform.analytics.read` see cross-tenant platform analytics (signups, tenant health, plan mix, GMV/payment volume, support load, AI usage/cost) with tenant-level drill-down only where policy allows.
  - Platform analytics must never leak one tenant's private data to another tenant; use aggregated/pseudonymized data by default.
- **Analytics module:** start as a core module with read models/materialized views and aggregation jobs; avoid heavy analytical queries directly on transactional tables. Move to a read replica or separate warehouse later only if query load or retention needs justify it.
- **Metric domains:**
  - **Sales/revenue:** gross/net sales, discounts, tax, refunds, returns, payment methods, average basket value, items per order, sales by hour/day/week/month, cashier/register/store performance.
  - **Orders/fulfillment:** in-store/online/bot channel split, order status funnel, pending/fulfilled/cancelled/refunded rates, fulfillment time, pickup/delivery performance.
  - **Inventory:** stock on hand/value, turnover, low/out-of-stock, negative-stock conflicts, stock movement ledger, shrinkage/adjustment reasons, reorder suggestions.
  - **Customers:** repeat purchase rate, customer lifetime value, segments/cohorts, top customers, new vs returning revenue, channel preference.
  - **Catalog:** product/category/variant performance, margins, slow movers, best sellers, price/discount effectiveness.
  - **Payments:** settlement status, failed/refunded/charged-back payments, provider fees, reconciliation gaps, cash vs digital mix.
  - **Staff/operations:** cashier throughput, shift summaries, task completion, cashup discrepancies.
  - **Support/AI:** ticket volume/response/resolution times, bot containment/handoff rate, AI order conversions, model cost per tenant/conversation.
- **Data design:** normalized PostgreSQL OLTP remains source of truth; analytics uses daily/hourly rollups, facts/dimensions or read models, versioned metric definitions, date dimension, and tenant/store scoping on every query.
- **Normalization:** standardize currency, timezone, tax treatment, order/payment statuses, and refund semantics before aggregating; keep immutable order/payment ledger events for reconciliation.
- **Refresh strategy:** near-real-time for operational dashboards (queues/events/outbox), hourly/daily for heavy rollups; show data freshness indicators in UI.
- **Delivery:** Angular admin dashboards with filters (date range, store, channel, category, staff, customer segment), drill-downs, CSV/XLSX/PDF exports, saved report definitions, and optional scheduled delivery via email/WhatsApp.
- **Governance:** metric definitions are versioned and documented; financial analytics reconcile with payment ledger and order totals; permissions and plan entitlements gate tenant advanced reports/export/scheduling, while vendor/platform analytics is restricted to vendor roles.

## 3. Architecture Principles & Best Practices

### Modularity

- **Modular monolith:** organize code by business capability/module (`Tenancy`, `Catalog`, `Inventory`, `Orders`, `Payments`, `Sync`, `Support`, `AI/Automation`, `Analytics`) with clear boundaries, not by technical layer alone.
- **Boundary rules:** modules expose use cases/contracts; avoid direct cross-module database writes. Cross-module communication goes through application interfaces or domain events/integration events.
- **Evolution path:** keep modules separable so a future extraction to a service is possible, but do not introduce microservice overhead prematurely.

### Layering & Code Organization

- **Domain:** entities, value objects, domain rules, enums. No dependency on EF Core, ASP.NET, or external SDKs.
- **Application:** use cases, commands/queries, DTOs/contracts, validation, authorization policies, interfaces/ports. Orchestrates domain logic.
- **Infrastructure:** EF Core/PostgreSQL, Identity, file/payment providers, messaging/jobs, external adapters. Implements application interfaces.
- **Web/API/UI host:** ASP.NET Core composition root, controllers/minimal endpoints, Razor Pages, auth wiring, middleware, DI configuration. No business rules in controllers/pages.
- **Angular client:** feature-based structure (`pos`, `admin`, `shared`, `core`), typed API clients, offline/sync isolated in core services.

### Best Practices

- **API-first contracts:** OpenAPI as source of truth; generate Angular clients with NSwag to prevent DTO drift.
- **Validation:** validate at boundaries (DTO/request validators) and enforce invariants in domain/application.
- **Multi-tenancy by design:** tenant scoping enforced in application services and EF Core query filters; tenant-aware integration tests required.
- **Idempotency & reliability:** idempotency keys for sync/payment/webhook/bot-message operations; background jobs must be retry-safe.
- **Security:** least privilege RBAC, permission-based authorization, secret management, audit logs, input validation, secure webhook signature verification.
- **Observability:** structured logging, correlation IDs, health checks, metrics/traces for sync/payment/analytics-refresh flows.
- **Testing:** unit tests for domain/application rules, integration tests for API/EF/tenancy/sync/reconciliation, contract tests between core/payments/AI services, prompt/tool tests for AI order parsing, and end-to-end tests for critical POS checkout/sync flows.
- **Maintainability:** consistent formatting/linting, CI checks, small PRs, ADRs for key decisions, and migrations reviewed before deploy.

## 4. Core Domain Modules

| Module | Responsibilities | MVP |
|---|---|---|
| Tenancy & Stores | Tenant/store setup, branding, domain/slug, settings | Yes |
| Onboarding & Provisioning | Signup wizard, store setup, staff invites, register/device setup, seed data, bulk import | Phase 1 |
| Storefront Customization | Tenant-controlled theme, logo/colors, navigation, page content, SEO, and preview/publish tooling | Phase 2/3 |
| Identity & Access | Staff and vendor users, roles, permissions, tenant-scoped delegation, device/register assignment, strict permission enforcement (buyers are in Customers) | Yes |
| Plans & Entitlements | Access tiers, plan limits, feature flags/gating, usage/quota checks | Phase 4 (design earlier) |
| Billing & Subscriptions | Trials, invoices, upgrades/downgrades, overages, dunning, billing history | Phase 4 (design earlier) |
| Support & Helpdesk | Tenant support tickets, internal ticket workflow, SLA/status tracking, customer support entry points | Phase 3/4 |
| Notifications | Email/SMS/push/WhatsApp notifications, templates, preferences, logs, retries | Phase 1/2 |
| Media & Storage | Product images, logos, receipts, exports, thumbnails, quotas, CDN | Phase 1 |
| AI & Automation | WhatsApp/Telegram/web bots, AI order taking, support assistants, scheduled/reporting automations, notifications | Phase 4+ |
| Catalog | Products, categories, variants, prices, taxes, images | Yes |
| Search | Product/customer/order/storefront search, filters, ranking, search analytics | Phase 2/3 |
| Tax, Pricing & Promotions | Tax rates/rules, currency/rounding, coupons, discounts, price rules | Phase 1 basic; Phase 3 advanced |
| Inventory | Stock levels, adjustments, low-stock alerts, negative-stock flags | Yes (basic) |
| Supplier & Purchasing | Suppliers, purchase orders, goods receipt, transfers, cycle counts | Phase 4 |
| POS Sales | Cart, discounts, taxes, receipts, payments, refunds/voids | Yes |
| Shift & Cashup | Register open/close, float, cash movements, cashup, discrepancies | Phase 2 |
| Offline Sync | Local queue, idempotent sync, conflict handling, sync status | Yes |
| Order Management | Unified in-store/online orders, statuses, fulfillment, cancellations/refunds | Phase 2 |
| Fulfillment & Delivery | Pickup/delivery, shipping fees, pickup codes, delivery status/providers | Phase 3 |
| Returns & Exchanges | Return authorization, partial refunds, restock rules, exchange flow | Phase 3 |
| Customers | Tenant-owned customer (buyer) profiles and purchase history across channels; staff management via `customers.read/manage/export`; optional buyer accounts (guest checkout, password, one-time code, Google, Apple) on a separate auth scheme ([ADR 0006](decisions/0006-storefront-customers-and-buyer-accounts.md)) | Phase 2 (records, staff management, POS); Phase 3 (buyer accounts) |
| Loyalty & Marketing | Points, store credit, gift cards, campaigns, segments | Phase 4+ |
| Payments | Cash/manual in core; Payvessel/SafeHaven via payments microservice, webhooks, reconciliation | Phase 2/3 |
| Storefront | Public catalog, product pages, online checkout/order capture | Phase 2/3 |
| Platform Ops | Tenant impersonation, maintenance mode, global flags, announcements, suspend/unsuspend | Phase 4 |
| Analytics & BI | Tenant + vendor/platform KPI dashboards, sales/inventory/customer/payment/staff/support/AI analytics, exports, saved/scheduled reports | Basic MVP; comprehensive Phase 4+ |

## 5. Multi-Tenancy & Security Design

- **Tenancy model:** shared PostgreSQL database with `TenantId` on tenant-owned tables; add global EF Core query filters to prevent cross-tenant leaks.
- **Tenant resolution:** by subdomain/slug (`store.alcance.one` or `/s/{slug}`) for storefront; by authenticated user claims for admin/POS API.
- **Roles (initial):**
  - Vendor/platform: `PlatformSuperAdmin`.
  - Tenant: `TenantOwner`, `StoreManager`, `Cashier`, plus custom tenant roles.
- **Tenant management boundary:**
  - `PlatformSuperAdmin` is a vendor/platform role. It manages the platform and can create/suspend/configure tenants. It is not a tenant role.
  - `TenantOwner` is the tenant business owner. It manages their own tenant: stores, branding/settings, users, roles/permissions, billing, in-store/online operations, and tenant-scoped analytics.
  - `StoreManager`, `Cashier`, and other staff can manage resources only within explicitly granted permissions. They may be delegated tenant-management or analytics permissions (e.g., `tenant.settings.manage`, `users.manage`, `analytics.read`, `analytics.export`) by the owner, but they cannot access other tenants.
  - `PlatformSuperAdmin` has separate vendor/platform-scoped analytics permissions (e.g., `platform.analytics.read`); tenant staff never inherit vendor/platform analytics access.
- **Permissions:** use RBAC with granular permissions (e.g., `orders.read`, `orders.manage`, `orders.refund`, `catalog.read`, `catalog.manage`, `inventory.read`, `inventory.adjust`, `users.manage`, `roles.manage`, `tenant.settings.manage`, `storefront.customize`, `storefront.publish`, `support.manage`, `ai.configure`, `automation.manage`, `analytics.read`, `analytics.export`, `analytics.configure`, `customers.read`, `customers.manage`, `customers.export`, `platform.analytics.read`) so owners can delegate safely. Default customer access: read for Owner/StoreManager/Cashier, manage for Owner/StoreManager, export for Owner only.
- **Strict access control:**
  - Authorize on the server at API/application boundaries, not only by hiding UI controls.
  - Use policy-based authorization (`CanManageOrders`, `CanAdjustInventory`, `CanManageUsers`, `CanManageTenantSettings`) plus resource/tenant checks.
  - Default deny: no permission means no access; explicitly grant least privilege per role/user.
  - Tenant isolation must be checked on every request and every query, including all tenant staff users and all analytics queries/dashboards/exports.
  - Platform analytics uses separate policies and never exposes raw tenant/customer PII to tenant users or other tenants.
  - Sensitive actions require explicit permissions: refunds/voids, price overrides, stock adjustments, user/role changes, storefront publish, payment settings, AI/automation configuration, any AI action that creates/modifies orders, analytics export/configuration, and vendor/platform analytics drill-down.
  - UI permissions mirror server permissions for good UX, but never serve as the security boundary.
- **Auth (staff):** ASP.NET Core Identity + JWT/cookie as appropriate; short-lived access tokens, refresh flow for SPA; device/register identity for POS.
- **Auth (buyers):** a separate `Customer` cookie scheme on the storefront, never the staff scheme. The cookie is host-only (path-scoped on `/s/{slug}`) and bound to its tenant. Sign-in is by password, email one-time code, Google, or Apple, always at one tenant. Google/Apple go through a platform auth host with single-use, tenant-bound handoff codes, because providers do not accept wildcard callback URLs. Customer email is unique per tenant, not platform-wide. See [ADR 0006](decisions/0006-storefront-customers-and-buyer-accounts.md).
- **Input validation & output safety:** validate and normalise every input at the API boundary (allow-lists, limits, strict binding), and encode or sanitise every output (escaped HTML, neutralised CSV cells, re-encoded images, no internals in errors). The full rules are in the [Phase 1 plan](phase-1-admin-catalog-plan.md#input-validation-and-output-safety).
- **Auditability:** audit log for logins, permission/role changes, price changes, stock adjustments, refunds, voids, sync conflicts, storefront publishes, tenant-setting changes, AI actions/tool calls, and automation executions.
- **Idempotency:** every offline-created sale/payment gets a client-generated UUID; API treats it as an idempotency key.

## 5A. Plans, Tiers & Feature Entitlements

- **Goal:** support future access tiers where different businesses get different features/limits without forking the codebase.
- **Design early:** keep plan/tier checks isolated behind an `IEntitlementService` or feature-gating layer so business logic does not hardcode plan names everywhere.
- **Model:** tenant has a `Plan`/subscription; plan defines entitlements such as enabled features, seat limits, store limits, order volume, support level, and storage/upload limits.
- **Enforcement:** check entitlements server-side at the application/API boundary; UI uses the same entitlement metadata to show locked features and upgrade prompts.
- **Examples:** Basic (POS + catalog + basic dashboard), Growth (online storefront + standard analytics/exports), Pro (advanced roles, multi-store, advanced analytics, scheduled reports, integrations, priority support). Platform-wide analytics is not tenant-tier gated and is restricted to platform roles.
- **Rollout:** design schema and authorization hooks in Phase 0/1; enforce a minimal set in Phase 4+.

## 6. Offline POS Mode (Critical Path)

### Local Data

- **Dexie.js tables:** `products`, `categories`, `customers`, `registerState`, `pendingSales`, `syncLog`, `config`.
- Store only data needed for POS operation; refresh catalog snapshots periodically or on change.

### Sale Flow

1. Cashier completes sale in Angular POS.
2. App writes sale locally as `PendingSync` with `clientSaleId` (UUID), timestamp, register/device ID, and cashier ID.
3. Receipt is generated immediately from local data.
4. Service Worker or online listener pushes pending sales to `POST /api/sync/sales`.
5. API validates, persists idempotently, and returns sync result.
6. Client marks sale `Synced` or `Conflict/Failed` with an actionable reason.

### Conflict Policy

- **Never block checkout** due to stale stock if sale is already completed locally.
- **Inventory conflicts:** accept sale, record stock movement, flag negative inventory for reconciliation.
- **Price/catalog conflicts:** server validates against accepted rules and logs discrepancies. For MVP, prefer the snapshot price used at checkout but record server price delta.
- **Duplicates:** dedupe by `clientSaleId`; repeated sync returns the original result.

## 7. Suggested Solution Structure

```text
alcance-one/
  AlcanceOne.sln
  src/
    AlcanceOne.Web/                 # ASP.NET Core host: API, tenant Razor Pages storefront, static SPA hosting
    AlcanceOne.Domain/              # Entities, enums, value objects, domain rules
    AlcanceOne.Application/         # Use cases, DTO/contracts, validators, interfaces
    AlcanceOne.Infrastructure/      # EF Core, PostgreSQL, Identity, integrations, migrations
    AlcanceOne.Payments/            # Payments microservice: Payvessel/SafeHaven adapters, webhooks, reconciliation
    AlcanceOne.Payments.Domain/
    AlcanceOne.Payments.Infrastructure/
    AlcanceOne.AIAutomation/        # AI/Automation microservice: channel bots, LLM orchestration, automations
    AlcanceOne.AIAutomation.Domain/
    AlcanceOne.AIAutomation.Infrastructure/
    AlcanceOne.Analytics/           # Analytics module: read models, rollups, exports, scheduled reports
    AlcanceOne.Billing/             # Billing/subscriptions module: trials, invoices, dunning
    AlcanceOne.Notifications/       # Notification templates, preferences, delivery logs, providers
    AlcanceOne.Media/               # Blob storage abstraction, uploads, thumbnails, CDN URLs
    AlcanceOne.Search/              # Search indexing/querying abstraction
  client/
    pos-admin/                      # Angular PWA: tenant POS/admin + vendor/platform console
      src/app/features/tenant/
        pos/                        # offline checkout
        admin/                      # stores, staff, settings
        storefront-customization/   # theme, navigation, page content, preview/publish
        support/                    # tickets, messages, status
        ai-automation/              # channel setup, bot persona, automations, logs
        analytics/                  # tenant dashboards, reports, exports
        onboarding/                 # tenant setup, staff invites, import
        billing/                    # subscription, invoices, payment methods, usage
        notifications/
        inventory-purchasing/
        fulfillment-returns/
        promotions-loyalty/
      src/app/features/vendor/
        platform-ops/               # tenant management, global settings, audit
        analytics/                  # platform analytics
        billing/                    # plans, entitlements, platform billing
      src/app/core/offline/         # Dexie, sync queue, connectivity
      src/app/core/api/             # NSwag-generated clients
      src/app/core/auth/            # permissions, policies, entitlement checks
  tests/
    AlcanceOne.Domain.Tests/
    AlcanceOne.Application.Tests/
    AlcanceOne.Api.IntegrationTests/
    AlcanceOne.Analytics.Tests/
  docs/
    architecture.md
    sync.md
```

**Deployment shape:** core platform as one ASP.NET Core app + PostgreSQL; payments and AI/Automation are separate service deployments as described. Angular build output served from `AlcanceOne.Web/wwwroot` or proxied in dev. Avoid a separate Node backend.

## 8. Data Model (Initial)

| Entity | Key fields |
|---|---|
| Tenant | Id, Name, Slug, PlanId, Status |
| Plan | Id, Name, Tier, Features (JSONB), Limits (JSONB), SupportLevel, Price |
| Store | Id, TenantId, Name, Address, TaxSettings, Currency |
| StorefrontTheme | Id, TenantId, LogoUrl, PrimaryColor, SecondaryColor, Font, LayoutStyle, CustomCss(limited/sanitized) |
| StorefrontPage | Id, TenantId, Slug, Title, Blocks (JSONB), IsPublished |
| StorefrontSetting | Id, TenantId, Domain, Slug, SeoTitle, SeoDescription, Navigation (JSONB), PublishedAt |
| User | Id, TenantId, Email, Role, IsActive (staff and vendor users only) |
| VariantBarcode | Id, TenantId, VariantId, Code, Type (Manufacturer/Supplier/Internal); unique per tenant |
| GoodsReceipt | Id, TenantId, StoreId, SupplierId, SupplierInvoiceNumber, Source (Manual/Import/InvoiceScan/Voice), DocumentMediaId, Status, ReceivedAt, ReceivedByUserId |
| GoodsReceiptLine | Id, GoodsReceiptId, VariantId, Quantity, UnitCost, BatchNumber, ExpiryDate, MatchConfidence |
| Batch | Id, TenantId, VariantId, BatchNumber, ExpiryDate, ReceivedAt, SupplierId (Phase 4, with Supplier & Purchasing) |
| Customer | Id, TenantId, FirstName, LastName, Email, NormalizedEmail, EmailVerifiedAt, Phone, PhoneVerifiedAt, Source, Status, IsDeleted; unique per tenant by email/phone |
| CustomerCredential | CustomerId, TenantId, PasswordHash (nullable), SecurityStamp, AccessFailedCount, LockoutEndUtc |
| CustomerExternalLogin | Id, TenantId, CustomerId, Provider (Google/Apple), ProviderSubject, ProviderEmail |
| CustomerOneTimeCode | Id, TenantId, NormalizedTarget, Purpose, CodeHash, ExpiresAtUtc, Attempts, ConsumedAtUtc |
| Register/Device | Id, StoreId, Name, LastSyncAt |
| Product | Id, TenantId, Name, SKU, Description, IsActive |
| ProductVariant | Id, ProductId, Attributes (JSONB), Price, Cost, Barcode |
| InventoryItem | Id, StoreId, VariantId, OnHand, Reserved, ReorderLevel |
| Order | Id, TenantId, StoreId, Channel (InStore/Online), ClientSaleId, CustomerId, RegisterId, CashierId, Status, FulfillmentStatus, Total, CreatedAt |
| OrderLine | Id, OrderId, VariantId, Qty, UnitPrice, Discount, Tax |
| Payment | Id, OrderId, Method, Amount, ProviderRef, Status |
| PaymentAttempt | Id, OrderId, Provider, ProviderRef, IdempotencyKey, Status, RequestPayload, ResponsePayload |
| ProviderWebhook | Id, Provider, EventId, SignatureVerifiedAt, Payload, ProcessedAt, RetryCount |
| StockMovement | Id, StoreId, VariantId, QtyDelta, Reason, SourceId |
| SyncConflict | Id, TenantId, OrderId/EntityId, Type, Details, ResolvedAt |
| Role | Id, TenantId (nullable for platform roles), Name |
| Permission | Id, Key, Description, Category |
| RolePermission | RoleId, PermissionId |
| UserRole | UserId, RoleId, StoreId (optional scope) |
| EntitlementUsage | Id, TenantId, Metric, Value, Period |
| SupportTicket | Id, TenantId, RequesterUserId, Subject, Status, Priority, AssignedToUserId, Category |
| SupportMessage | Id, TicketId, AuthorUserId, Body, IsInternal, CreatedAt |
| AiConversation | Id, TenantId, Channel, ExternalUserId, CustomerId, Status, AssignedToUserId, LastMessageAt |
| AiMessage | Id, ConversationId, Direction, Role, Text, ToolCalls (JSONB), Confidence, CreatedAt |
| AiToolRun | Id, TenantId, ToolName, Inputs (JSONB), Outputs (JSONB), Status, Error, CreatedAt |
| AutomationRule | Id, TenantId, Name, Trigger, Conditions (JSONB), Actions (JSONB), IsEnabled |
| AutomationRun | Id, TenantId, RuleId, Status, StartedAt, CompletedAt, Error, Metadata (JSONB) |
| MetricDefinition | Id, Key, Name, Description, FormulaVersion, Scope (Tenant/Platform) |
| AnalyticsFactDaily | Id, Scope, TenantId (nullable for platform), StoreId (nullable), Date, Metric, Value, Dimensions (JSONB), UpdatedAt |
| InventorySnapshotDaily | Id, TenantId, StoreId, VariantId, Date, OnHand, Reserved, StockValue |
| ReportDefinition | Id, TenantId, Name, Type, QueryConfig (JSONB), OwnerUserId, IsShared |
| ScheduledReport | Id, TenantId, ReportDefinitionId, Frequency, Recipients (JSONB), NextRunAt, IsEnabled |
| ReportExport | Id, TenantId, ReportDefinitionId, Format, StorageUrl, Status, CreatedByUserId, CreatedAt |
| Subscription | Id, TenantId, PlanId, Status, TrialEndsAt, CurrentPeriodStart, CurrentPeriodEnd |
| Invoice | Id, TenantId, SubscriptionId, Number, Status, Subtotal, Tax, Total, IssuedAt, PaidAt |
| InvoiceLine | Id, InvoiceId, Description, Quantity, UnitPrice, Amount, Metadata (JSONB) |
| NotificationTemplate | Id, TenantId (nullable for platform), Key, Channel, Subject, Body, IsActive |
| Notification | Id, TenantId, UserId (nullable), Channel, Recipient, TemplateKey, Payload (JSONB), Status, SentAt, RetryCount |
| NotificationPreference | Id, TenantId, UserId, Channel, EventType, IsEnabled |
| MediaAsset | Id, TenantId, Path, Url, MimeType, SizeBytes, Width, Height, StorageKey, CreatedByUserId |
| ImportJob | Id, TenantId, EntityType, Status, SourceUrl, ProcessedRows, ErrorReportUrl, CreatedByUserId |
| ExportJob | Id, TenantId, EntityType, Status, Filters (JSONB), ResultUrl, CreatedByUserId |
| Promotion | Id, TenantId, Name, Type, Rules (JSONB), StartsAt, EndsAt, IsActive |
| Coupon | Id, TenantId, PromotionId, Code, UsageLimit, UsedCount, IsActive |
| LoyaltyAccount | Id, TenantId, CustomerId, PointsBalance, StoreCredit |
| LoyaltyTransaction | Id, LoyaltyAccountId, OrderId, PointsDelta, Reason, CreatedAt |
| Supplier | Id, TenantId, Name, Contact, Address, IsActive |
| PurchaseOrder | Id, TenantId, StoreId, SupplierId, Number, Status, ExpectedAt, Total |
| PurchaseOrderLine | Id, PurchaseOrderId, VariantId, QtyOrdered, QtyReceived, UnitCost |
| StockTransfer | Id, TenantId, FromStoreId, ToStoreId, Status, RequestedByUserId, CompletedAt |
| StockTransferLine | Id, StockTransferId, VariantId, Qty |
| CycleCount | Id, TenantId, StoreId, Status, ScheduledAt, CompletedAt, CompletedByUserId |
| CycleCountLine | Id, CycleCountId, VariantId, ExpectedQty, CountedQty, Difference |
| RegisterShift | Id, TenantId, StoreId, RegisterId, CashierId, OpenedAt, ClosedAt, OpeningFloat, ClosingAmount, Status |
| CashMovement | Id, RegisterShiftId, Type, Amount, Reason, CreatedByUserId |
| ReturnRequest | Id, TenantId, OrderId, StoreId, Status, Reason, TotalRefund, Restock, ApprovedByUserId |
| ReturnLine | Id, ReturnRequestId, OrderLineId, Qty, RefundAmount, Condition |
| Fulfillment | Id, TenantId, OrderId, Type (Pickup/Delivery), Status, Provider, TrackingRef, PickupCode, ScheduledAt |
| ApiKey | Id, TenantId, Name, KeyHash, Scopes (JSONB), LastUsedAt, RevokedAt |
| WebhookSubscription | Id, TenantId, Url, Events (JSONB), SecretHash, Status, FailureCount |
| FeatureFlag | Id, TenantId (nullable), Key, Scope, IsEnabled, Conditions (JSONB) |

## 9. Delivery Roadmap

### Phase 0 — Foundation (1–2 weeks)

Detailed implementation sequence: [Phase 0 Foundation Implementation Plan](phase-0-foundation-plan.md).

- Repo setup, solution structure, CI, lint/test, Docker/Postgres dev environment.
- EF Core + Identity + tenancy scaffolding + base audit/logging.
- Angular workspace, Angular Material/PrimeNG choice, NSwag pipeline.
- Feature-flag foundation, API versioning policy, dependency/security scanning in CI.
- Test strategy: unit/integration/contract/e2e layers, analytics and tenancy test guards.
- Decide initial RTO/RPO, backup strategy, log retention, and demo/seed tenant data.

**Exit criteria:** authenticated user can log into a tenant-scoped app shell, CI checks run, and a seeded demo tenant exists.

### Phase 1 — Admin & Catalog MVP (2–3 weeks)

Implementation sequence: [Phase 1 implementation plan](phase-1-admin-catalog-plan.md). Decisions: [ADR 0007](decisions/0007-phase-1-decisions.md).

- Store/user/role management.
- Product/category/variant CRUD, pricing, basic inventory.
- API contracts + generated Angular client.
- Tenant onboarding/provisioning wizard and staff invite flow.
- Media/blob storage abstraction, image upload, and storage quota hooks.
- Core tax/currency/timezone/locale settings and basic invoice numbering.
- Bulk import/export foundation for products. Customer import moves to Phase 2 with the `Customer` entity ([ADR 0007](decisions/0007-phase-1-decisions.md)).
- Notification foundation: templates, preferences, delivery log, email first.

**Exit criteria:** store owner can onboard a tenant, configure catalog/stock/tax settings, invite staff, upload media, import products, and receive basic system notifications.

### Phase 2 — POS Offline MVP (3–4 weeks)

- POS UI: product lookup, cart, tax/discount, cash payment, receipt.
- Dexie local DB, pending sale queue, connectivity indicator.
- Sync endpoint with idempotency, stock movement, conflict flags.
- Register shift open/close, opening float, cash movements, and cashup summary.
- Device provisioning, local DB encryption, device deactivation/wipe, and clock-skew handling.
- Receipt templates with PDF/email/WhatsApp output and thermal printer hooks.
- Customers: tenant-owned `Customer` records and `customers.*` permissions; admin customer list, detail, and edit; POS attaches or creates a customer on a sale, offline via the Dexie `customers` table ([ADR 0006](decisions/0006-storefront-customers-and-buyer-accounts.md)).
- Offline/online network chaos tests and replay/duplicate sale tests.

**Exit criteria:** cashier can complete sales and cashup offline, sync reliably when online, and the tenant can safely deactivate/recover a POS device.

### Phase 3 — Storefront Customization, Payments & Unified Orders (2–4 weeks)

- Razor Pages storefront by tenant slug/domain.
- **Storefront customization tooling** in admin: logo/colors/font, navigation builder, reusable content blocks/pages, SEO settings, preview, and publish workflow.
- Public product pages, cart, and online checkout/order capture.
- Buyer accounts ([ADR 0006](decisions/0006-storefront-customers-and-buyer-accounts.md)): guest checkout creates or updates the customer record; optional accounts with password and email one-time code; Google and Apple sign-in via the platform auth host; order history for signed-in buyers; claiming guest orders after email verification.
- Search: product/customer/order/storefront search, filters, ranking, and zero-result tracking.
- Unified order management in admin: view/filter in-store and online orders, update statuses (pending, paid, processing, fulfilled, cancelled/refunded).
- Fulfillment basics: pickup/delivery, shipping fees, pickup codes, delivery status.
- Returns/exchanges and partial refunds with restock rules and audit trail.
- Promotions/coupons foundation with approval/limit rules.
- SEO details: sitemap, robots, canonical URLs, Open Graph, structured data, per-product meta.
- Payments microservice integration for Payvessel/SafeHaven: payment intents, webhook verification, refund support, and reconciliation.
- Cash/manual payment support continues in the core app.

**Exit criteria:** tenant can customize and publish their storefront; public customer can search, order (as a guest or signed in), and receive status notifications; buyer sessions can never satisfy a staff policy; tenant can manage in-store/online orders, fulfillment, returns, and payments from the same admin workflow.

### Phase 4 — Analytics, Plans, Support, Hardening & Operations (ongoing)

- Plans/tiers/entitlements and usage limits with server-side enforcement.
- Billing lifecycle: trials, invoices, upgrades/downgrades, overages, dunning, cancellation/reactivation.
- Support tickets/messages, internal assignment, status/priority, and customer support entry points.
- AI/automation foundations: channel adapters, bot configuration, AI order taking pilot (WhatsApp/Telegram), escalation to staff, usage/cost tracking.
- AI governance: prompt injection defenses, eval sets, accuracy metrics, human approval thresholds, model fallback, cost anomaly alerts.
- Comprehensive tenant analytics: KPI dashboards, drill-downs, metric definitions, saved reports, CSV/XLSX/PDF exports, and scheduled delivery.
- Vendor/platform analytics: tenant health, plan mix, GMV/payment volume, support load, AI usage/cost, with policy-controlled drill-down.
- Supplier/purchasing workflows, stock transfers, cycle counts, and reorder automation.
- Loyalty, store credit, gift cards, campaigns, and customer segments.
- Platform ops tooling: tenant impersonation with audit, maintenance mode, global flags, announcements, suspend/unsuspend.
- Public API/webhooks foundation: API keys, scoped tokens, rate limits, external event subscriptions.
- Security/compliance hardening: MFA/SSO, OWASP checklist, SAST/dependency scanning, secret rotation, PII encryption, GDPR/data subject requests, data retention/deletion.
- Release engineering: feature flags, canary/blue-green, rollback, zero-downtime migrations, API deprecation policy.
- Performance/accessibility: POS checkout latency budgets, storefront Core Web Vitals, WCAG checks, cross-browser/tablet testing.
- Backup/DR: RTO/RPO targets, PITR, restore drills, incident runbooks, status page, log retention.
- Permission/audit, AI action/tool-run and automation logs.
- Observability (structured logs, health checks, metrics, SLOs/alerts/tracing).

## 10. DevOps / Solo-Dev Defaults

- **Local dev:** Docker Compose for PostgreSQL; `dotnet watch` + Angular dev proxy.
- **CI:** GitHub Actions — build, test, format/lint, EF migration check, SAST/dependency scanning, contract tests, analytics/tenancy guards.
- **Environments:** `dev` -> `staging` -> `prod`; separate DBs, secrets via env/secret manager.
- **Deployment:** core as one container/app service + managed Postgres; payments and AI/Automation as separate services; keep infra simple initially.
- **Release strategy:** feature flags, canary/blue-green when practical, rollback plan, API versioning/deprecation policy, zero-downtime migration checklist.
- **Observability:** Serilog structured logs, correlation IDs, health endpoints, metrics/traces, SLOs/alerts, error tracking (Sentry/App Insights/etc.).
- **Incident response:** runbooks for sync failures, payment/webhook failures, AI/automation failures, tenant data issues, and DB recovery.
- **Backups/DR:** automated daily Postgres backups, PITR, defined RTO/RPO, periodic restore drills, log retention policy.

## 11. Key Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Offline sync bugs cause lost/duplicate sales | High | Client UUID idempotency, append-only sync logs, integration tests for replay/duplicate/network drop |
| Cross-tenant data leak | High | TenantId filters, tenant-scoped integration tests, code review checklist |
| Inventory drift from offline sales | Medium | Accept sale, flag negative stock, reconciliation UI, stock movement ledger |
| Scope creep for solo dev | High | Strict MVP: catalog + POS + sync before storefront/payments/support/tier polish |
| Payment webhook inconsistency / payments microservice complexity | Medium | Verify signatures, idempotent webhook handlers, outbox/inbox, reconciliation jobs, contract tests between services |
| Permission bugs expose unauthorized features/data | High | Server-side policy checks, resource/tenant guards, default deny, permission + tenancy integration tests |
| Tier/feature gating applied inconsistently | Medium | Central entitlement service, plan metadata, boundary enforcement, entitlement tests |
| AI actions produce incorrect orders/prices/promises | High | Tool-call allowlist, customer confirmation, confidence thresholds, human handoff, audit logs, prompt/tool tests |
| Bot/channel abuse, privacy, or cost overruns | Medium/High | Channel signature validation, rate limits, opt-in/opt-out, PII minimization, per-tenant quotas, token/cost monitoring |
| Analytics shows wrong/misleading KPIs | Medium | Versioned metric definitions, currency/timezone tax normalization, reconciliation with orders/payments ledger, analytics tests |
| Analytics leaks cross-tenant or platform data | High | Tenant filters on every query/export, scope-specific policies, platform role isolation, analytics access tests |
| Poor onboarding/import causes tenant setup failure | Medium | Setup wizard, validated import templates, preview/dry-run, rollback of partial imports |
| Billing/tier mismatch blocks or over-grants features | Medium | Central entitlement checks, billing webhooks idempotent, plan metadata tests, invoice/subscription reconciliation |
| Notification delivery failure hides critical events | Medium | Provider abstraction, delivery logs, retries/backoff, fallback channels, notification preferences |
| Tax/currency/rounding errors produce wrong totals | High | Tenant tax/currency config, versioned rounding rules, invoice numbering, totals reconciliation tests |
| POS device loss exposes local data | High | Local DB encryption, device deactivation/wipe, PIN/kiosk mode, remote logout, audit |
| Compliance/privacy breach (PII, GDPR, PCI scope) | High | Data minimization, encryption, retention/deletion policies, consent, SAST/dependency scanning, compliance checklist |
| Release/migration failure causes downtime | High | Feature flags, zero-downtime migration checklist, canary/blue-green, rollback plan, migration tests |
| Returns/refunds/fulfillment workflows create stock or money drift | Medium | Approval limits, restock rules, reconciliation jobs, audit trail, workflow tests |

## 12. Decisions to Confirm Before Build

1. **Payments:** confirm Payvessel/SafeHaven coverage per market/currency, and whether both are required for MVP; confirm webhook/refund/settlement requirements.
2. **Tenancy shape:** single store per tenant initially, or multi-store from day one?
3. **POS hardware:** receipt printer, barcode scanner, cash drawer, touchscreen/tablet?
4. **Order channels:** should online orders support pickup, delivery, or both in MVP?
5. **Storefront customization depth:** theme-only MVP, or also content blocks/navigation/pages from the start?
6. **Inventory policy:** allow negative stock on offline conflict, or hard-block when online? How should online orders reserve/decrement stock?
7. **Support model:** platform-only support, in-app tenant support desk, or customer-facing support chat/tickets too?
8. **Access tiers:** expected tiers/limits from day one, and should tier enforcement be active in MVP or designed now/enforced later?
9. **Staff permission depth:** simple predefined roles, or fully configurable roles/permissions per tenant from the start?
10. **AI/automation scope:** which channels first (WhatsApp, Telegram, web chat), and should bots only take orders with confirmation or also handle payments/refunds?
11. **AI provider/model choice:** preferred LLM/provider, data residency/privacy constraints, and monthly budget/usage caps?
12. **Analytics scope:** standard tenant dashboards only, custom report builder, vendor/platform analytics, scheduled reports, or all of these in phases?
13. **Analytics freshness/retention:** near-real-time vs hourly/daily rollups, and how much history must be retained?
14. **Deployment target:** Azure, VPS/Docker, Render/Fly/Railway, or other?
15. **Onboarding/import:** self-serve signup or sales-assisted onboarding? Which data must be importable from day one?
16. **Billing model:** free trial, fixed plans, usage overages, or hybrid? Who collects tenant subscription payments?
17. **Tax/currency/locale:** first country/currency/tax regime, inclusive vs exclusive pricing, and required languages/timezones?
18. **POS operations:** are shifts, float, cash drawer, and cashup required for MVP or Phase 2?
19. **Returns/fulfillment/promotions:** which of returns, delivery, coupons, loyalty, and gift cards are MVP vs later?
20. **Notification channels:** email only at first, or SMS/push/WhatsApp required early?
21. **Security/compliance:** MFA/SSO, GDPR/data subject requests, PCI scope, retention periods, and audit retention requirements?
22. **Reliability targets:** acceptable RTO/RPO, uptime SLO, sync lag SLO, and payment reconciliation SLA?
23. **Public API:** should tenants/partners get API keys/webhooks in MVP or later?
24. **Accessibility/performance:** WCAG target, POS latency budget, storefront Core Web Vitals target, and supported devices?
25. **Vendor console:** should vendor/platform operations stay as a separate area in the Angular admin PWA for now, or become a separate application later?
26. **OCR and voice:** which OCR/document-extraction and speech providers, on-device or cloud speech, which languages and accents first (for example Nigerian English, Pidgin, Yoruba, Hausa, Igbo, Swahili), and label-printer hardware for internal barcodes? See §14.

**Resolved for Phase 1 ([ADR 0007](decisions/0007-phase-1-decisions.md)):**
- 2: multi-store from day one, with tenant-wide prices, per-store stock, and one currency per tenant.
- 9: base roles only.
- 14 and 20, in part: provider-neutral S3-compatible storage and SMTP email; email is the only channel in Phase 1.
- 15: vendor-created tenants with an owner invite; no self-serve signup yet.
- 17: country presets (NG, GH, KE, ZA, US, GB), pre-selected from the browser, all fields editable.

**Resolved:** buyer accounts and customer management. Customers are tenant-owned buyer records, with optional accounts (password, one-time code, Google, Apple), separate per tenant, and managed by staff through `customers.*` permissions. See [ADR 0006](decisions/0006-storefront-customers-and-buyer-accounts.md).

## 13. Additional Gaps & Next Planning Additions

This section captures items that were previously implied or missing entirely. The most important ones are now reflected in the architecture table, core modules, data model, roadmap, risks, and decisions above.

### 13.1 Foundation Additions

- **Vendor/tenant boundary:** canonical terminology, separate scopes, separate permissions, and separate analytics boundaries as defined in ADR 0002.
- **Tenant onboarding & provisioning:** signup, store setup, slug/domain, currency/timezone/tax, first admin/staff invites, register/device setup, seed catalog, bulk import, activation/suspension.
- **Subscription billing lifecycle:** trials, invoices, upgrades/downgrades, overages, failed payments/dunning, cancellation/reactivation, billing history. Design early even if enforced later.
- **Central notifications:** email/SMS/push/WhatsApp templates, user preferences, event routing, delivery logs, retries/backoff, fallback channels.
- **File/blob storage & media:** product images, logos, receipts, exports, thumbnails, CDN, upload validation, storage quotas, tenant-scoped URLs.
- **Tax, currency & localization:** tax rates/rules, inclusive/exclusive pricing, rounding, multi-currency, exchange rates, timezone, language, date/number formats, RTL if needed.
- **Security & compliance hardening:** MFA/SSO, password/session policies, refresh-token rotation, device trust, OWASP checklist, SAST/dependency scanning, secret rotation, PII encryption, GDPR/data subject requests, retention/deletion, PCI scope.
- **Backup, DR & incident response:** RTO/RPO, PITR, restore drills, runbooks for sync/payment/AI failures, status page, alerting/on-call, log retention.
- **Release engineering:** feature flags separate from entitlements, canary/blue-green, rollback, zero-downtime migrations, API versioning/deprecation, release checklist.
- **Testing depth:** performance/load, POS latency budgets, offline network chaos, cross-browser/tablet, accessibility/WCAG, security tests, migration rollback tests, backup/restore tests.
- **Data import/export & portability:** CSV product/customer import, validation preview, duplicate detection, legacy POS templates, full tenant export, tenant archive/deletion.

### 13.2 Product Workflow Additions

- **Shift & cashup:** register open/close, float, cash-in/cash-out, cash drawer, end-of-shift cashup, discrepancies, handover.
- **Returns, refunds & exchanges:** return authorization, full/partial refunds, restock rules, exchange flow, approval limits, refund reconciliation, audit trail.
- **Fulfillment & delivery:** pickup/delivery, shipping fees, pickup codes, delivery status/providers, dispatch notes, failed-delivery retry.
- **Supplier & purchasing:** suppliers, purchase orders, goods receipt, stock transfers between stores, cycle counts, reorder automation.
- **Promotions & loyalty:** coupons, promotion rules, loyalty points, store credit, gift cards, campaigns, segments, stacking rules, approvals.
- **Search:** product/customer/order/storefront search, faceted filters, ranking, synonyms, popular searches, zero-result tracking.
- **Platform operations:** tenant impersonation with audit, maintenance mode, global feature flags, announcements, suspend/unsuspend, tenant data export for support.
- **Public API/partner integrations:** API keys, scoped tokens, public OpenAPI docs, webhooks, rate limits, integration audit logs.
- **AI governance:** prompt injection defenses, evaluation sets, order-parsing accuracy metrics, hallucination monitoring, human approval thresholds, model fallback, content moderation, cost anomaly alerts.
- **Storefront SEO/growth:** sitemap, robots, canonical URLs, Open Graph/Twitter cards, JSON-LD structured data, per-product meta tags, Core Web Vitals budget.
- **Device/offline operations:** local DB encryption, device deactivation/wipe, PIN/kiosk mode, clock-skew handling, catalog snapshot versioning, queue replay tooling.

### 13.3 Recommended Priority

1. Do **onboarding, storage, notifications, tax/currency, security basics, CI/security scanning, and backup/DR decisions** in Phase 0/1.
2. Do **shift/cashup, device management, receipt/printing, and offline chaos tests** in Phase 2.
3. Do **search, fulfillment, returns, promotions, and SEO details** in Phase 3.
4. Do **billing lifecycle, supplier/purchasing, loyalty, platform ops, public API, AI governance, DR drills, accessibility, and performance budgets** in Phase 4+.

## 14. Future Outlook: OCR, Voice Input and Barcode-less Items

Goal: make stock intake and checkout fast for tenants whose stock arrives in bulk on paper invoices, and whose shelves hold many items without barcodes. These features build on the hooks Phase 1 puts in place: several barcodes per variant, internal barcodes, stock movements that record a source document and batch, and an import pipeline with a preview and confirm step ([Phase 1 plan](phase-1-admin-catalog-plan.md)).

### Scan supplier invoices into stock (OCR)

A tenant who has just received a large delivery photographs or uploads the supplier's invoice instead of typing it in.

1. **Capture:** the PWA camera or a PDF upload. The original is kept as a tenant-scoped `MediaAsset` linked to the receipt.
2. **Extract:** the AI & Automation service reads the supplier, invoice number and date, and each line: description, quantity, unit, cost, batch/lot number and expiry date.
3. **Match each line to a variant,** using in order:
   - barcode
   - the supplier's own code (`VariantBarcode` of type Supplier)
   - mappings learned from earlier invoices from that supplier
   - fuzzy name matching, with a confidence score
4. **Preview,** with the same rows and confirm step as the CSV import:
   - **Batch number missing:** the user types it in, or accepts a generated internal batch id (for example `RCV-20270115-3`).
   - **Expiry missing:** the user is prompted when the product is marked as expiring.
   - **Unmatched line:** the user maps it to an existing product or creates a new one; that mapping is remembered for the supplier.
   - **Duplicate invoice:** the same supplier and invoice number is flagged before anything is applied.
5. **Confirm:** the user confirms, which needs `inventory.adjust`. This creates a `GoodsReceipt` with stock movements (source `InvoiceScan`, the document reference, batch, expiry and unit cost) and updates costs.

### Voice commands (mainly at the POS)

- Push-to-talk in the POS and the stockroom. Example commands:
  - "two Coke fifty-centilitre" adds to the cart
  - "set Indomie chicken to forty-eight in the Ikeja store" sets a stock count
  - "how many Peak milk tins left?" looks up stock
- Speech becomes a structured command, which is **always shown as a confirmation card** before anything changes. Commands that change stock or prices require the same permissions as the screen equivalent.
- **Offline:** use on-device speech recognition where the device supports it, otherwise only when online. The POS must never depend on voice to complete a sale.
- **Accuracy:** an evaluation set covering the tenants' languages and accents, measured before release.

### Items without barcodes

- **Internal barcodes** from the GS1 restricted-circulation range (prefix 20–29), generated per tenant (Phase 1), with shelf and item labels printed from the POS (Phase 2, with receipt printing).
- **Quick keys:** a visual grid with images for produce, loose items and favourites (Phase 2).
- **Weighed items:** variable-weight barcodes from scales, with price or weight embedded in the code (Phase 2/3).
- **Fast search** by name, recent and favourite items, and later voice (above).
- **Later:** recognising items from the camera.

### Safety rules

These extend the AI governance rules in §13.2:
- **Nothing extracted or spoken is applied automatically.** Every change goes through a preview and an explicit confirmation by a user with the right permission.
- **Auditing:** each change records its source (scan or voice), the model and version, the confidence, and the original document or transcript.
- **Extracted text is data, never instructions:** an invoice cannot inject commands into the AI service. The provider receives only one tenant's document, and usage has cost caps (decision 11).

### Phasing

| When | What |
|---|---|
| Phase 1 | Several barcodes per variant; internal barcodes; stock movements record a source document, batch and expiry; staged import with preview and confirm |
| Phase 2 | Barcode-less POS: quick keys, label printing, scale barcodes |
| Phase 4 | Goods receipts and invoice scanning, with Supplier & Purchasing and the AI & Automation service; batch-level stock, first-expiry-first-out and expiry alerts |
| Phase 4+ | Voice commands in the POS and stockroom; recognising items from the camera |

Open decision: plan decision 26 (providers, on-device or cloud speech, languages, label printers).

