# Documentation instructions

These rules apply to all files under `docs/`.

- `alcance-one-plan.md` is the source of truth for target scope and roadmap.
- `decisions/*.md` files are Architecture Decision Records. Do not silently contradict them.
- ADR 0002 defines vendor and tenant boundaries. Never use `vendor` to mean a tenant merchant.
- When a repository, architecture, or tooling decision changes, add a new ADR instead of rewriting history.
- Mark superseded ADRs as superseded and link to the replacement.
- Keep the plan current with major module, data model, roadmap, risk, and decision changes.
- Distinguish clearly between planned capabilities and implemented capabilities.
- Prefer concise, durable documentation over temporary status notes.
