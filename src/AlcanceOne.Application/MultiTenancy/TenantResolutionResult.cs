using AlcanceOne.Domain.Common;

namespace AlcanceOne.Application.MultiTenancy;

public sealed record TenantResolutionResult(
    UserScope Scope,
    Guid? TenantId = null,
    Guid? UserId = null,
    Guid? StoreId = null)
{
    public static TenantResolutionResult None => new(UserScope.None);

    public static TenantResolutionResult ForVendor(Guid userId) =>
        new(UserScope.Vendor, UserId: userId);

    public static TenantResolutionResult ForTenant(
        Guid tenantId,
        Guid userId,
        Guid? storeId = null) =>
        new(UserScope.Tenant, tenantId, userId, storeId);

    /// <summary>
    /// Context for non-HTTP system work (seeding, background jobs) acting inside one
    /// tenant or the vendor scope, with no acting user. Never produced by request
    /// resolution, so an HTTP request can never obtain it.
    /// </summary>
    public static TenantResolutionResult ForSystem(UserScope scope, Guid? tenantId = null) =>
        scope switch
        {
            UserScope.Tenant when tenantId is { } id && id != Guid.Empty => new(UserScope.Tenant, id),
            UserScope.Tenant => throw new ArgumentException("Tenant system context requires a tenant id.", nameof(tenantId)),
            UserScope.Vendor when tenantId is null => new(UserScope.Vendor),
            UserScope.Vendor => throw new ArgumentException("Vendor system context must not carry a tenant id.", nameof(tenantId)),
            _ => throw new ArgumentException("System context scope must be Tenant or Vendor.", nameof(scope))
        };

    /// <summary>
    /// Anonymous storefront visitor. Uses <see cref="UserScope.Storefront"/>, not
    /// <see cref="UserScope.Tenant"/>, so tenant staff query filters and policies never match.
    /// </summary>
    public static TenantResolutionResult ForStorefront(Guid tenantId, Guid? storeId = null) =>
        new(UserScope.Storefront, tenantId, StoreId: storeId);
}
