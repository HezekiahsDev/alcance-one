using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Infrastructure.MultiTenancy;

public sealed class StaticTenantContext : ITenantContext
{
    public static readonly StaticTenantContext DesignTime =
        new(UserScope.Vendor, null, null, null);

    public StaticTenantContext(
        UserScope scope,
        Guid? tenantId = null,
        Guid? userId = null,
        Guid? storeId = null)
    {
        Scope = scope;
        TenantId = tenantId;
        UserId = userId;
        StoreId = storeId;
    }

    public Guid? TenantId { get; }

    public UserScope Scope { get; }

    public Guid? UserId { get; }

    public Guid? StoreId { get; }

    public void Apply(TenantResolutionResult result)
    {
    }

    public void Clear()
    {
    }
}
