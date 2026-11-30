# Backend instructions

These rules apply to all projects under `src/`.

- Target .NET 10 and use `AlcanceOne.slnx`.
- Preserve clean architecture boundaries:
  - `AlcanceOne.Domain` has entities, value objects, enums, and domain rules.
  - `AlcanceOne.Application` has use cases, DTOs, validators, ports, and authorization abstractions.
  - `AlcanceOne.Infrastructure` has EF Core, Identity, PostgreSQL, and external adapters.
  - `AlcanceOne.Web` is the host: API endpoints, Razor Pages storefront, and static SPA hosting.
- Do not put DbContext types or provider SDK code in Domain.
- Do not put ASP.NET Core request/response types in Domain or Application unless explicitly justified.
- Use EF Core global query filters for tenant-scoped entities and keep explicit tenant checks at application/API boundaries.
- Add EF Core migrations for schema changes; never hand-edit migration history casually.
- Separate tenant-scoped endpoints/services from vendor/platform endpoints/services by route, namespace, and policy.
- Do not add `TenantId` to vendor/platform-only records, and do not leave tenant-owned records without it.
- Keep provider-specific payment and AI code inside their service projects.
- Prefer idempotent endpoints and background handlers.
- Add or update tests for new domain rules, authorization rules, tenant filters, and API behavior.
- Follow `../.editorconfig`: four-space C# indentation, file-scoped namespaces where practical, and clear async naming.
