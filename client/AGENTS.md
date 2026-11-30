# Frontend instructions

These rules apply to all code under `client/`.

- The POS/Admin client is Angular 22, routing-enabled, SCSS, PWA, and uses Dexie.js for offline data.
- Tenant surfaces are POS, Admin, and storefront-customization tooling; the public storefront itself is Razor Pages in `src/AlcanceOne.Web`.
- Vendor/platform console screens are a separate area and must not be mixed into tenant workflows.
- Keep tenant feature code in `src/app/features/tenant` and vendor/platform console code in `src/app/features/vendor`; keep shared infrastructure in `src/app/core` and reusable UI in `src/app/shared`.
- Do not place vendor/platform screens inside tenant feature folders, or tenant business workflows inside vendor feature folders.
- API calls must use the generated/typed client workflow. Do not hand-maintain duplicate DTOs when a generated client is available.
- Permission and entitlement checks in the UI are for UX only. They are never the security boundary.
- Offline queue logic must be idempotent and retry-safe.
- Do not store secrets in the browser app.
- Keep IndexedDB schemas versioned and migration-safe.
- Update PWA caching configuration when adding assets or routes that must work offline.
- Follow the project Prettier configuration and two-space indentation for TypeScript, HTML, SCSS, JSON, and web manifests.
- Run `npm run build` for any frontend change; run `npm test` when behavior changes.
