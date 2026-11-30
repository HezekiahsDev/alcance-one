namespace AlcanceOne.Domain.Common;

public enum UserScope
{
    None = 0,

    /// <summary>Authenticated staff user of one tenant.</summary>
    Tenant = 1,

    /// <summary>Authenticated platform-owner (vendor) user.</summary>
    Vendor = 2,

    /// <summary>
    /// Anonymous public storefront visitor, resolved from a tenant slug or host.
    /// Request context only: never assigned to a user, role, or audit entry, and
    /// it grants none of the tenant staff visibility that <see cref="Tenant"/> does.
    /// </summary>
    Storefront = 3
}
