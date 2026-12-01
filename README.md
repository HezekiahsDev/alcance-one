# Alcance One

[![CI](https://github.com/HezekiahsDev/alcance-one/actions/workflows/ci.yml/badge.svg)](https://github.com/HezekiahsDev/alcance-one/actions/workflows/ci.yml)

Alcance One is a multi-tenant retail platform for small businesses. It brings in-store POS, online ordering, storefronts, payments, staff management, analytics, support, and AI-assisted automation into one system.

This repository is the **single public monorepo** for the project. The repository strategy is documented in [ADR 0001](docs/decisions/0001-repo-strategy.md), and the full product/technical plan is in [docs/alcance-one-plan.md](docs/alcance-one-plan.md).

> **Status:** Phase 0 foundation implemented. The modular monolith backend (ASP.NET Core + EF Core + PostgreSQL), Angular PWA workspace, Docker development database, and CI are in place. Phase 0 delivers authentication, tenant/vendor RBAC, the foundation API, and integration tests. Remaining product capabilities below are the target roadmap and are not implemented yet.

## Table of contents

- [Vision](#vision)
- [Domain terminology](#domain-terminology)
- [Target capabilities](#target-capabilities)
- [Architecture](#architecture)
- [Repository layout](#repository-layout)
- [Technology stack](#technology-stack)
- [Prerequisites](#prerequisites)
- [Local setup](#local-setup)
- [Running the projects](#running-the-projects)
- [Environment configuration](#environment-configuration)
- [Testing and CI](#testing-and-ci)
- [Offline POS design](#offline-pos-design)
- [Security and tenancy](#security-and-tenancy)
- [Current milestone](#current-milestone)
- [Next steps](#next-steps)
- [Documentation](#documentation)
- [AI coding workflow](#ai-coding-workflow)
- [Troubleshooting](#troubleshooting)
- [License](#license)

## Vision

Alcance One is built for retailers that need:

- A fast, offline-capable point of sale for in-store sales.
- A unified admin dashboard for catalog, stock, staff, customers, orders, and reporting.
- Public, customizable, SEO-friendly storefronts.
- One order system for both in-store and online channels.
- Payment integrations with Payvessel and SafeHaven through a dedicated payments service.
- Optional AI-assisted order taking through WhatsApp, Telegram, and web chat.
- Tenant analytics and vendor/platform analytics.
- Strict role, permission, and plan-based access control.

The initial architecture favors a **modular monolith** for the core platform, with separate deployable services where isolation is valuable: Payments and AI/Automation.

## Domain terminology

| Term | Meaning |
|---|---|
| **Vendor** | The platform owner/operator of Alcance One. Owns the platform, plans, global settings, tenant lifecycle, and platform analytics. |
| **Tenant** | A business/customer account on the platform. Owns its stores, catalog, staff, customers, orders, storefront, POS operations, admin settings, and tenant analytics. |
| **Store** | A physical or logical location inside a tenant. |
| **Tenant user** | A tenant owner, manager, cashier, or permitted staff member. Access is limited to that tenant. |
| **Vendor user** | A platform operator or support/admin user. Access is limited to vendor/platform scope. |

A tenant has three product surfaces:

1. **Storefront** — public, tenant-branded, SEO-friendly ordering site.
2. **POS** — offline-capable PWA for in-store checkout.
3. **Admin** — tenant dashboard for catalog, inventory, staff, orders, settings, and reports.

The vendor has a separate platform-console concern for tenant management, plans, billing, global flags, platform analytics, and audit. See [ADR 0002](docs/decisions/0002-tenant-vendor-boundaries.md).

## Target capabilities

### Tenants

Tenant owners and permitted tenant staff will be able to:

- Manage stores, branding, domains/slugs, tax settings, and currency.
- Manage products, categories, variants, pricing, and inventory.
- Sell in-store through an offline-capable POS.
- Manage online and in-store orders in one place.
- Customize their public storefront with themes, content blocks, navigation, and SEO settings.
- Configure staff roles and granular permissions.
- View sales, inventory, customer, payment, staff, support, and AI analytics.
- Manage support tickets and customer conversations.
- Use promotions, loyalty, gift cards, returns, exchanges, and fulfillment workflows as later phases.

### Vendor / platform operators

Vendor platform administrators will be able to:

- Create, suspend, and configure tenants.
- Manage plans, entitlements, usage limits, and billing.
- View cross-tenant platform analytics.
- Manage global feature flags, announcements, and maintenance mode.
- Investigate sync, payment, support, and AI issues with audit trails.

## Architecture

### High-level topology

```text
Tenant surfaces
  ├── Angular POS + Admin PWA
  └── Public Razor Pages storefront

Vendor surface
  └── Platform console area in the Angular admin PWA

          |
          v
Core ASP.NET Core Web API
  ├── Tenant scope: tenancy, identity, catalog, inventory, orders, tenant analytics
  ├── Vendor scope: tenant management, plans, entitlements, billing, platform analytics
  ├── Support, Notifications, Media, Search
  └── PostgreSQL
          |
          ├── Payments microservice (Payvessel / SafeHaven)
          └── AI & Automation microservice (WhatsApp / Telegram / web chat)
```

### Architectural principles

- **Modular monolith first** for the core transactional system.
- **Separate services** for payments and AI/automation because they have different security, scaling, webhook, provider, and reliability needs.
- **Shared database with tenant isolation** using `TenantId` and EF Core global query filters.
- **OpenAPI/NSwag-generated clients** to keep Angular DTOs aligned with the .NET API.
- **Idempotency everywhere** for offline sales, payments, webhooks, bot messages, and background jobs.
- **Short local ACID transactions** inside each service; no distributed transactions across services.
- **Outbox/inbox pattern** for reliable cross-service communication.
- **Server-side authorization** with RBAC, separate tenant/vendor scopes, and default deny.

### Project responsibilities

| Project | Responsibility | Current state |
|---|---|---|
| `AlcanceOne.Web` | Core API host, tenant Razor Pages storefront, POS/admin SPA hosting | Scaffolded |
| `AlcanceOne.Domain` | Entities, value objects, domain rules, enums | Scaffolded |
| `AlcanceOne.Application` | Use cases, contracts, validators, ports/interfaces | Scaffolded |
| `AlcanceOne.Infrastructure` | EF Core, PostgreSQL, Identity, adapters | Scaffolded, no real integrations yet |
| `AlcanceOne.Payments*` | Payments microservice, Payvessel/SafeHaven adapters, webhooks, reconciliation | Scaffolded |
| `AlcanceOne.AIAutomation*` | Bot channels, LLM orchestration, automations | Scaffolded |
| `AlcanceOne.Analytics` | Read models, rollups, exports, scheduled reports | Scaffolded |
| `AlcanceOne.Billing` | Trials, invoices, plan changes, dunning | Scaffolded |
| `AlcanceOne.Notifications` | Email/SMS/push/WhatsApp notification abstraction | Scaffolded |
| `AlcanceOne.Media` | Blob storage, uploads, thumbnails, CDN URLs | Scaffolded |
| `AlcanceOne.Search` | Search abstraction, filters, ranking | Scaffolded |
| `client/pos-admin` | Angular PWA for tenant POS/admin and vendor platform console | Scaffolded with PWA + Dexie |
| `tests/*` | Unit, integration, and analytics tests | Templates only |

## Repository layout

```text
alcance-one/
  .github/
    workflows/
      ci.yml                       # .NET and Angular CI
  .opencode/
    agents/alcance-one.md
    skills/alcance-one-conventions/SKILL.md
  .config/                         # Local .NET tool manifests, when added
  AGENTS.md                        # Root project ground rules
  README.md
  client/
    pos-admin/                     # Angular tenant POS/admin + vendor console PWA
      src/app/
        core/
          api/generated/           # Future generated OpenAPI clients
          auth/{guards,services,models}/
          offline/{db,sync,connectivity}/
        features/
          tenant/
            pos/{components,models,services}/
            admin/{components,models,services}/
            storefront-customization/{components,models,services}/
            support/{components,models,services}/
            ai-automation/{components,models,services}/
            analytics/{components,models,services}/
            onboarding/{components,models,services}/
            billing/{components,models,services}/
            notifications/{components,models,services}/
            inventory-purchasing/{components,models,services}/
            fulfillment-returns/{components,models,services}/
            promotions-loyalty/{components,models,services}/
          vendor/
            platform-ops/{components,models,services}/
            analytics/{components,models,services}/
            billing/{components,models,services}/
        shared/{components,directives,pipes,models}/
      public/
        manifest.webmanifest
        icons/
      ngsw-config.json
  docs/
    alcance-one-plan.md
    AGENTS.md
    decisions/
      0001-repo-strategy.md
      0002-tenant-vendor-boundaries.md
  src/
    AlcanceOne.Domain/
      Common/ MultiTenancy/ Identity/ Platform/
      Catalog/ Inventory/ Orders/ Support/ Audit/
    AlcanceOne.Application/
      Common/ MultiTenancy/ Authorization/ Entitlements/
      Tenant/ Vendor/ Catalog/ Inventory/ Orders/ Support/
    AlcanceOne.Infrastructure/
      Persistence/{Configurations,Migrations}/
      Identity/ MultiTenancy/ Authorization/ ExternalServices/
    AlcanceOne.Web/
      Endpoints/{Tenant,Vendor}/
      Areas/Storefront/Pages/
      Middleware/
      wwwroot/storefront/
    AlcanceOne.Payments.Domain/
      PaymentIntents/ Providers/ Webhooks/ Reconciliation/
    AlcanceOne.Payments.Infrastructure/
      Persistence/ Providers/{Payvessel,SafeHaven}/ Webhooks/
    AlcanceOne.Payments/
      Endpoints/{Payments,Webhooks}/ Workers/
    AlcanceOne.AIAutomation.Domain/
      Conversations/ Channels/ Orders/ Automations/
    AlcanceOne.AIAutomation.Infrastructure/
      Persistence/ Channels/{WhatsApp,Telegram}/ Providers/
    AlcanceOne.AIAutomation/
      Endpoints/{Webhooks,Bots}/ Workers/
    AlcanceOne.Analytics/
      ReadModels/ Rollups/ Reports/ Exports/
    AlcanceOne.Billing/
      Subscriptions/ Invoices/ Dunning/
    AlcanceOne.Notifications/
      Templates/ Preferences/ Providers/
    AlcanceOne.Media/
      Storage/ Images/
    AlcanceOne.Search/
      Indexing/ Querying/
  tests/
    AlcanceOne.Domain.Tests/
      MultiTenancy/ Identity/ Catalog/ Inventory/ Orders/
    AlcanceOne.Application.Tests/
      Authorization/ MultiTenancy/ UseCases/
    AlcanceOne.Api.IntegrationTests/
      Tenant/ Vendor/ Storefront/
    AlcanceOne.Analytics.Tests/
      Rollups/ Exports/
  .editorconfig
  .env.example
  .gitignore
  AlcanceOne.slnx
  docker-compose.yml
  global.json
  opencode.jsonc
```

## Technology stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Web API on .NET 10 |
| Solution format | `AlcanceOne.slnx` |
| Database | PostgreSQL 17 via Docker Compose |
| ORM/data access | EF Core + Npgsql (PostgreSQL) |
| Core app | `AlcanceOne.Web` (minimal API endpoints + Razor Pages storefront skeleton) |
| Payments | Dedicated ASP.NET Core microservice |
| AI/Automation | Dedicated ASP.NET Core microservice |
| Frontend | Angular 22 PWA |
| Offline storage | Dexie.js / IndexedDB |
| API contracts | OpenAPI |
| UI library | Angular Material or PrimeNG, decision pending |
| CI | GitHub Actions |
| Local infrastructure | Docker + Docker Compose |

## Prerequisites

Install these before working locally:

- **.NET SDK 10.0+** — the repo pins a compatible SDK through `global.json`.
- **Node.js 22+** and **npm 10+**.
- **Docker** with Docker Compose.

The environment used for the initial scaffold:

| Tool | Version |
|---|---|
| .NET SDK | 10.0.115 |
| Node.js | 22.22.3 |
| npm | 10.9.8 |
| Angular CLI | 22.3.0 |
| Docker | 29.9.3 |
| Docker Compose | v5.7.0 |

## Local setup

### 1. Clone the repo

```bash
git clone git@github.com:HezekiahsDev/alcance-one.git
cd alcance-one
```

### 2. Configure local environment

```bash
cp .env.example .env
```

The defaults are for local development only. Do not use them in staging or production.

### 3. Start PostgreSQL

```bash
docker compose up -d postgres
```

Check that the database is healthy:

```bash
docker compose ps
docker compose logs -f postgres
```

PostgreSQL is exposed on `localhost:5432` by default.

### 4. Build and test the .NET solution

```bash
dotnet restore AlcanceOne.slnx
dotnet build AlcanceOne.slnx -c Release
dotnet test AlcanceOne.slnx -c Release --no-build
```

### 5. Install and run the Angular app

```bash
cd client/pos-admin
npm ci
npm start
```

The Angular dev server runs at `http://localhost:4200` and proxies `/api` to the API at `http://localhost:5172` (`proxy.conf.json`), so run the API as well. The app and API must share a site because the refresh token is an HttpOnly cookie ([ADR 0008](docs/decisions/0008-browser-session-and-api-contract.md)).

The typed API client in `src/app/core/api/generated` is generated from the committed OpenAPI document. After changing an API endpoint, build the .NET solution (which regenerates `client/pos-admin/openapi/alcance-one.json`), then:

```bash
cd client/pos-admin
npm run api:generate
```

Commit both the document and the generated client; CI fails if either is out of date.

Build the PWA for production:

```bash
cd client/pos-admin
npm run build
```

The output is written to `client/pos-admin/dist/pos-admin`.

## Running the projects

Run each service from the repository root in separate terminals:

```bash
# Core API
dotnet run --project src/AlcanceOne.Web

# Payments service
dotnet run --project src/AlcanceOne.Payments

# AI & Automation service
dotnet run --project src/AlcanceOne.AIAutomation
```

Service ports are defined by each project's `launchSettings.json`. The core API listens on `http://localhost:5172`, which the Angular dev server proxies.

## Environment configuration

The repository tracks `.env.example`, not `.env`.

| Variable | Default | Purpose |
|---|---|---|
| `POSTGRES_DB` | `alcance_one_dev` | Local database name |
| `POSTGRES_USER` | `alcance_one` | Local database user |
| `POSTGRES_PASSWORD` | `dev-password` | Local-only database password |
| `POSTGRES_PORT` | `5432` | Host port for PostgreSQL |
| `ConnectionStrings__Default` | local connection string | Example .NET connection string |
| `RateLimiting__Auth__PermitLimit` / `__WindowSeconds` | `10` / `60` | Per-IP limit on login and refresh |
| `Storefront__RootDomains__0` | `localhost` (Development), none otherwise | Domain under which `{slug}.{root}` storefront hosts resolve |

Current rule: **never commit secrets**. Use `.env`, `appsettings.Local.json`, environment variables, or a secret manager for anything sensitive.

## Testing and CI

### .NET

```bash
dotnet test AlcanceOne.slnx
```

Current test projects:

- `AlcanceOne.Domain.Tests`
- `AlcanceOne.Application.Tests`
- `AlcanceOne.Api.IntegrationTests`
- `AlcanceOne.Analytics.Tests`

### Angular

```bash
cd client/pos-admin
npm test
npm run build
```

### CI

The workflow in `.github/workflows/ci.yml` runs on pushes to `main` and pull requests:

- .NET restore, build, and tests using `global.json`.
- Angular dependency install with `npm ci` and production build.

## Offline POS design

The POS is designed to continue selling when the network is unavailable.

1. The Angular PWA stores a POS snapshot in IndexedDB using Dexie.js.
2. A completed sale is written locally as `PendingSync` with a client-generated `clientSaleId`.
3. A receipt is produced immediately from local data.
4. Connectivity returns, and the queue posts to the core API.
5. The API deduplicates by `clientSaleId`, applies stock movements, and records conflicts.
6. The client marks the sale as `Synced`, `Conflict`, or `Failed`.

Checkout is never blocked because stock data was stale. Negative stock and price discrepancies are flagged for reconciliation.

## Security and tenancy

The target security model includes:

- Tenant-scoped data with `TenantId` on tenant-owned tables.
- EF Core global query filters plus application-level tenant checks.
- Vendor role: `PlatformSuperAdmin`; tenant roles: `TenantOwner`, `StoreManager`, `Cashier`, plus custom tenant roles.
- Separate vendor and tenant scopes; neither scope inherits permissions from the other.
- Granular permissions such as `orders.read`, `orders.refund`, `inventory.adjust`, `storefront.publish`, `analytics.export`, and `platform.analytics.read`.
- Default-deny server-side authorization.
- Explicit permissions for sensitive actions: refunds, voids, price overrides, stock adjustments, role changes, payment settings, AI actions, and analytics exports.
- Webhook signature verification for payments, bots, and external providers.
- Audit logs for logins, permission changes, financial actions, AI actions, and tenant settings.

## Current milestone

Phase 0 foundation is implemented and verified:

- [x] Public monorepo decision
- [x] GitHub repo created and pushed
- [x] .NET 10 modular-monolith solution (`AlcanceOne.slnx`)
- [x] Angular 22 PWA workspace with Dexie.js offline storage
- [x] Docker Compose PostgreSQL 17
- [x] GitHub Actions CI (PostgreSQL service + .NET tests + Angular build)
- [x] Root `.gitignore`, `.editorconfig`, `global.json`, `.env.example`
- [x] Architecture plan and ADRs (0001 repo strategy, 0002 tenant/vendor boundaries, 0003 Phase 0 decisions, 0004 auth hardening, 0005 data integrity and identity isolation)
- [x] OpenCode `AGENTS.md`, skill, and project agent
- [x] Phase 0 internal folder scaffold
- [x] EF Core + Identity + Npgsql with migrations `InitialFoundation`, `AddSystemRoleKey`, `IdentityIntegrity`
- [x] Domain entities/rules: base entities, `UserScope`, `TenantStatus`, `PermissionScope`, `SlugRules`, `Tenant`, `Store`, `Permission`, `RolePermission`, `RefreshToken`, `UserStatus`, `AuditLog`
- [x] Application contracts: tenancy (`ITenantContext`, `ITenantResolver`), auth DTOs, identity token/audit interfaces, `PermissionConstants`, `AuthorizationPolicies`, `ClaimConstants`, `IPermissionService`
- [x] Infrastructure: `ApplicationUser`/`ApplicationRole`, `JwtOptions`, `TenantContext`, `StaticTenantContext`, `AppDbContext` (tenant query filters, soft-delete timestamps), EF configurations, factory, `TenantResolver`, `PermissionService` (server-side DB resolution, 5-minute cache), `AuditService`, `JwtTokenService`, `RefreshTokenService` (hashed, rotated, revocable, family reuse detection), `PermissionSeeder`, `IdentitySeeder`, `DatabaseInitializer`
- [x] Web host: JWT bearer auth, tenant resolution middleware (after auth, before authorization), default-deny fallback policy, tenant/vendor policies and handlers
- [x] API endpoints: `/health`, `/api/auth/*` (login, refresh, logout, me), `/api/tenant/stores`, `/api/vendor/tenants`
- [x] Auth hardening ([ADR 0004](docs/decisions/0004-phase-0-auth-hardening.md)): account lockout, per-IP rate limit on login/refresh, failed-login auditing, atomic refresh-token rotation, separate `Storefront` scope
- [x] Data integrity and identity isolation ([ADR 0005](docs/decisions/0005-phase-0-data-integrity.md)): tenant filter on users and roles with `IdentityLookup` for sign-in, foreign keys and scope check constraints, unique email, `stores.read`, configured storefront root domains
- [x] Opt-in demo seed data (`Seed:DemoData=true` with `Seed:Demo:Password`)
- [x] Pinned local `dotnet-ef` 10.0.15 (`.config/dotnet-tools.json`)
- [x] Integration tests: Docker PostgreSQL fixture (dedicated DB per run) covering migration/seed, login scopes, `/api/auth/me`, refresh rotation + family revocation, tenant store isolation, cashier/vendor denial, vendor/tenant separation, storefront slug/host resolution
- [x] .NET build and tests verified (96 tests passing)
- [x] Angular production build verified
- [x] Docker Compose config verified

## Next steps

Remaining roadmap capabilities (not implemented yet):

- Razor Pages storefront under `src/AlcanceOne.Web`
- Angular tenant admin UI under `client/pos-admin/src/app/features/tenant`
- Angular vendor console under `client/pos-admin/src/app/features/vendor`
- Offline-capable POS with pending sale queue and background sync
- Payments microservice (Payvessel, SafeHaven)
- AI/Automation service with WhatsApp/Telegram/web bots
- Custom tenant roles beyond seeded base roles
- Permission cache invalidation (`IPermissionService.Invalidate`) once role/user management endpoints exist (deferred in [ADR 0005](docs/decisions/0005-phase-0-data-integrity.md))
- Entitlements/tiers and `IEntitlementService`
- OpenAPI client generation for Angular

## Documentation

- [Full project plan](docs/alcance-one-plan.md)
- [Phase 0 foundation implementation plan](docs/phase-0-foundation-plan.md)
- [Phase 1 admin & catalog implementation plan](docs/phase-1-admin-catalog-plan.md)
- [ADR 0001 — Repository strategy](docs/decisions/0001-repo-strategy.md)
- [ADR 0002 — Tenant and vendor boundaries](docs/decisions/0002-tenant-vendor-boundaries.md)
- [ADR 0003 — Phase 0 foundation decisions](docs/decisions/0003-phase-0-foundation-decisions.md)
- [ADR 0004 — Phase 0 auth hardening](docs/decisions/0004-phase-0-auth-hardening.md)
- [ADR 0005 — Phase 0 data integrity and identity isolation](docs/decisions/0005-phase-0-data-integrity.md)
- [ADR 0006 — Storefront customers and buyer accounts](docs/decisions/0006-storefront-customers-and-buyer-accounts.md)
- [ADR 0007 — Phase 1 decisions](docs/decisions/0007-phase-1-decisions.md)
- [ADR 0008 — Browser session and API contract](docs/decisions/0008-browser-session-and-api-contract.md)
- [CI workflow](.github/workflows/ci.yml)
- [Environment example](.env.example)

## AI coding workflow

This repository includes project-local OpenCode configuration so AI assistants and human contributors use the same ground rules.

| File | Purpose |
|---|---|
| `AGENTS.md` | Root ground rules loaded for all work |
| `src/AGENTS.md` | Backend-specific rules |
| `client/AGENTS.md` | Angular PWA-specific rules |
| `docs/AGENTS.md` | Planning and ADR rules |
| `.opencode/skills/alcance-one-conventions/SKILL.md` | Reusable change/review checklist |
| `.opencode/agents/alcance-one.md` | Default project coding agent |
| `opencode.jsonc` | Selects the default agent and asks before risky commands |

OpenCode uses the `alcance-one` agent by default in this project. To load the checklist manually in a prompt, mention `@alcance-one-conventions`.

The rules cover module boundaries, tenant/platform isolation, server-side authorization, entitlements, offline POS idempotency, secrets, documentation updates, and verification commands.

## Troubleshooting

### Docker port 5432 is already in use

Change `POSTGRES_PORT` in `.env`:

```env
POSTGRES_PORT=5433
```

Then restart PostgreSQL:

```bash
docker compose down
docker compose up -d postgres
```

### Wrong .NET SDK is selected

Check the active SDK:

```bash
dotnet --version
```

The repo uses `global.json` with `rollForward: latestFeature`. Install a compatible .NET 10 SDK if needed.

### Angular dependencies or build fail

Use the lock file and the expected Node version:

```bash
cd client/pos-admin
rm -rf node_modules
npm ci
npm run build
```

### Docker Compose environment looks wrong

Validate the Compose file:

```bash
docker compose config
```

## License

The repository is public, but no explicit `LICENSE` file has been added yet. Public visibility does not by itself grant a software license. Add a license before accepting external contributions or publishing releases.
