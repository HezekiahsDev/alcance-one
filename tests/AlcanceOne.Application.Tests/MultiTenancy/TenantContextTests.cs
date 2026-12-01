using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Application.Tests.MultiTenancy;

public class TenantContextTests
{
    [Fact]
    public void Apply_ThenClear_ResetsScope()
    {
        var context = new TestTenantContext();
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        context.Apply(TenantResolutionResult.ForTenant(tenantId, userId));

        Assert.Equal(UserScope.Tenant, context.Scope);
        Assert.Equal(tenantId, context.TenantId);
        Assert.Equal(userId, context.UserId);

        context.Clear();

        Assert.Equal(UserScope.None, context.Scope);
        Assert.Null(context.TenantId);
        Assert.Null(context.UserId);
    }

    [Fact]
    public void ForVendor_CarriesNoTenant()
    {
        var userId = Guid.NewGuid();
        var result = TenantResolutionResult.ForVendor(userId);

        Assert.Equal(UserScope.Vendor, result.Scope);
        Assert.Equal(userId, result.UserId);
        Assert.Null(result.TenantId);
    }

    [Fact]
    public void ForStorefront_IsNotTenantStaffScopeAndHasNoUser()
    {
        var tenantId = Guid.NewGuid();
        var result = TenantResolutionResult.ForStorefront(tenantId);

        Assert.Equal(UserScope.Storefront, result.Scope);
        Assert.NotEqual(UserScope.Tenant, result.Scope);
        Assert.Equal(tenantId, result.TenantId);
        Assert.Null(result.UserId);
    }

    private sealed class TestTenantContext : ITenantContext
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
}
