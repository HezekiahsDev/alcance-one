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

    [Fact]
    public void ForSystem_BuildsTenantAndVendorContextsWithoutUser()
    {
        var tenantId = Guid.NewGuid();

        var tenant = TenantResolutionResult.ForSystem(UserScope.Tenant, tenantId);
        var vendor = TenantResolutionResult.ForSystem(UserScope.Vendor);

        Assert.Equal((UserScope.Tenant, (Guid?)tenantId, (Guid?)null), (tenant.Scope, tenant.TenantId, tenant.UserId));
        Assert.Equal((UserScope.Vendor, (Guid?)null, (Guid?)null), (vendor.Scope, vendor.TenantId, vendor.UserId));
    }

    [Theory]
    [InlineData(UserScope.Tenant, false)]
    [InlineData(UserScope.Vendor, true)]
    [InlineData(UserScope.None, false)]
    [InlineData(UserScope.Storefront, true)]
    public void ForSystem_RejectsInvalidScopeTenantPairs(UserScope scope, bool withTenant)
    {
        Assert.Throws<ArgumentException>(() =>
            TenantResolutionResult.ForSystem(scope, withTenant ? Guid.NewGuid() : null));
    }

    [Fact]
    public void Use_RestoresPreviousContextOnDispose()
    {
        var context = new TestTenantContext();
        var original = TenantResolutionResult.ForTenant(Guid.NewGuid(), Guid.NewGuid());
        context.Apply(original);

        using (context.Use(TenantResolutionResult.ForSystem(UserScope.Vendor)))
        {
            Assert.Equal(UserScope.Vendor, context.Scope);
            Assert.Null(context.UserId);
        }

        Assert.Equal((original.Scope, original.TenantId, original.UserId), (context.Scope, context.TenantId, context.UserId));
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
