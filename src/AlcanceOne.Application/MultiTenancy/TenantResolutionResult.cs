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
    /// Anonymous storefront visitor. Uses <see cref="UserScope.Storefront"/>, not
    /// <see cref="UserScope.Tenant"/>, so tenant staff query filters and policies never match.
    /// </summary>
    public static TenantResolutionResult ForStorefront(Guid tenantId, Guid? storeId = null) =>
        new(UserScope.Storefront, tenantId, StoreId: storeId);
}
