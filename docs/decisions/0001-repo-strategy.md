# ADR 0001 — Repository Strategy

## Status

Accepted

## Context

Alcance One is a modular monolith with a few intentional separate deployables (Payments and AI/Automation) and an Angular PWA client. The project is currently solo-developed and needs fast iteration, shared contracts, consistent tooling, and low DevOps overhead.

## Decision

Use **one public GitHub monorepo** containing:

- .NET solution and shared modules
- Payments and AI/Automation service projects
- Angular POS/Admin PWA
- Razor Pages storefront host code
- docs, CI, local infrastructure, tests, and generated API client configuration

The repo will be public for now. If proprietary code or sensitive configuration is introduced later, visibility can be changed or sensitive components split out.

## Consequences

### Positive

- Single source of truth for architecture, contracts, CI, and docs.
- Easier cross-project changes (API contract + Angular client in one PR).
- One issue tracker, one CI pipeline, one clone command.
- Separate services can still be deployed independently from the same repo.

### Negative

- Larger repo as the system grows.
- CI must be scoped carefully to avoid rebuilding everything for every change.
- Clear folder/module boundaries are required to prevent coupling.

## Alternatives considered

- **Separate repo per service/app:** rejected for now due to higher context switching, cross-repo PRs, duplicated CI, and version coordination overhead.
- **Single repo per deployable only:** rejected because early development benefits from shared contracts and coordinated changes.

## Revisit when

- A module becomes owned by a separate team.
- Deployment/release cadence diverges significantly.
- Contract/versioning overhead exceeds monorepo coordination cost.
