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

    public static TenantResolutionResult ForStorefront(Guid tenantId, Guid? storeId = null) =>
        new(UserScope.Tenant, tenantId, StoreId: storeId);
}
