using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;

namespace AlcanceOne.Domain.Tests.Identity;

public class RolePermissionTests
{
    [Fact]
    public void Create_TenantMappingRequiresTenantId()
    {
        Assert.Throws<ArgumentException>(() =>
            RolePermission.Create(Guid.NewGuid(), Guid.NewGuid(), PermissionScope.Tenant, null));
    }

    [Fact]
    public void Create_VendorMappingRejectsTenantId()
    {
        Assert.Throws<ArgumentException>(() =>
            RolePermission.Create(Guid.NewGuid(), Guid.NewGuid(), PermissionScope.Vendor, Guid.NewGuid()));
    }

    [Fact]
    public void Create_AllowedTenantMappingStoresTenantId()
    {
        var tenantId = Guid.NewGuid();
        var mapping = RolePermission.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PermissionScope.Tenant,
            tenantId);

        Assert.Equal(tenantId, mapping.TenantId);
        Assert.Equal(PermissionScope.Tenant, mapping.Scope);
    }

    [Fact]
    public void Create_AllowedVendorMappingHasNoTenantId()
    {
        var mapping = RolePermission.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PermissionScope.Vendor,
            null);

        Assert.Null(mapping.TenantId);
        Assert.Equal(PermissionScope.Vendor, mapping.Scope);
    }
}
