# ADR 0002 — Tenant and Vendor Boundaries

## Status

Accepted

## Context

Early planning used the word **vendor** ambiguously. It sometimes referred to a merchant/customer using the platform and sometimes to the platform owner. That creates risk in permissions, analytics scope, data ownership, support workflows, and UI organization.

## Decision

Use these canonical terms everywhere in code, documentation, UI labels, and permissions:

- **Vendor** — the platform owner/operator of Alcance One. The vendor owns the platform, plans/entitlements, global settings, tenant lifecycle, and cross-tenant platform analytics.
- **Tenant** — a business/customer account on the platform. A tenant owns its stores, catalog, staff, customers, orders, storefront, POS operations, admin settings, and tenant-scoped analytics.
- **Store** — a physical or logical location inside a tenant.
- **Tenant user** — an owner, manager, cashier, or other staff member operating inside one tenant only.
- **Vendor user** — a platform operator or support/admin user operating across tenants under vendor-scoped permissions.

A tenant has three product surfaces:

1. **Storefront** — public, tenant-branded, SEO-friendly ordering site.
2. **POS** — offline-capable PWA for in-store checkout.
3. **Admin** — tenant dashboard for catalog, inventory, staff, orders, settings, and reports.

The vendor has a separate platform-console concern for tenant management, plans, billing, global flags, platform analytics, support oversight, and audit.

## Consequences

### Positive

- Clear ownership boundaries for data, permissions, and analytics.
- No ambiguity between tenant merchants and the platform owner.
- Easier to design route groups, UI areas, policies, and audit rules.

### Negative

- Existing documentation and early code that used "vendor" to mean merchant must be corrected.
- Contributors must consistently use the canonical terms.

## Naming rules

- Do not call a tenant merchant a vendor.
- Use `tenant scope` for merchant-owned data and analytics.
- Use `vendor scope` or `platform/vendor scope` for platform-owner data and analytics.
- Use `TenantId` only for tenant-owned records; do not add `TenantId` to platform/vendor-only records.
- Vendor users never inherit tenant permissions automatically.
- Tenant users never inherit vendor/platform permissions automatically.

## Revisit when

- The business introduces resellers, white-label operators, or partner agencies that need delegated platform access.
- A separate vendor console application is created instead of a vendor area in the existing admin PWA.
