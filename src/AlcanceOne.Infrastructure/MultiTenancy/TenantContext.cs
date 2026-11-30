using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Infrastructure.MultiTenancy;

public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }

    public UserScope Scope { get; private set; } = UserScope.None;

    public Guid? UserId { get; private set; }

    public Guid? StoreId { get; private set; }

    public void Apply(TenantResolutionResult result)
    {
        Scope = result.Scope;
        TenantId = result.TenantId;
        UserId = result.UserId;
        StoreId = result.StoreId;
    }

    public void Clear()
    {
        Scope = UserScope.None;
        TenantId = null;
        UserId = null;
        StoreId = null;
    }
}
