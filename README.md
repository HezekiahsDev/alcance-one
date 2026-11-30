# Alcance One

Alcance One is a multi-tenant retail platform combining an offline-capable POS, admin dashboard, public storefronts, payments, AI-assisted order taking, support, and analytics.

This repository is the **single public monorepo** for the project. See [ADR 0001](docs/decisions/0001-repo-strategy.md) for the repository strategy and [the full plan](docs/alcance-one-plan.md) for scope and roadmap.

## Repository layout

```text
alcance-one/
  src/
    AlcanceOne.Web/                 # Core API + Razor Pages storefront + SPA hosting
    AlcanceOne.Domain/              # Entities, value objects, domain rules
    AlcanceOne.Application/         # Use cases, contracts, validators, interfaces
    AlcanceOne.Infrastructure/      # EF Core, PostgreSQL, Identity, adapters
    AlcanceOne.Payments*/           # Payments microservice
    AlcanceOne.AIAutomation*/       # AI/Automation microservice
    AlcanceOne.Analytics/           # Read models, rollups, exports
    AlcanceOne.Billing/
    AlcanceOne.Notifications/
    AlcanceOne.Media/
    AlcanceOne.Search/
  client/
    pos-admin/                      # Angular PWA (POS + Admin)
  tests/
  docs/
  .github/workflows/ci.yml
```

## Prerequisites

- .NET SDK 10.0+ (pinned via `global.json`)
- Node.js 22+ and npm
- Docker + Docker Compose

## Local setup

```bash
# Start PostgreSQL
cp .env.example .env
docker compose up -d postgres

# Restore and build .NET solution
dotnet restore AlcanceOne.slnx
dotnet build AlcanceOne.slnx

# Run tests
dotnet test AlcanceOne.slnx

# Install Angular dependencies and run dev server
cd client/pos-admin
npm install
npm start
```

The Angular dev server runs at `http://localhost:4200`. PostgreSQL is exposed on `localhost:5432` by default.

## Current phase

Pre-Phase 0 environment setup:

- [x] Public monorepo decision
- [x] .NET solution skeleton with modular projects
- [x] Angular PWA workspace with Dexie.js
- [x] Docker Compose PostgreSQL
- [x] CI workflow
- [x] Architecture plan and ADR
- [ ] Phase 0 implementation begins after this setup is verified
