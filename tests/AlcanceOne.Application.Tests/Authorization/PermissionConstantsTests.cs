using AlcanceOne.Application.Authorization;

namespace AlcanceOne.Application.Tests.Authorization;

public class PermissionConstantsTests
{
    [Fact]
    public void VendorAndTenantPermissionsAreDisjoint()
    {
        var overlap = PermissionConstants.VendorPermissions
            .Intersect(PermissionConstants.TenantPermissions, StringComparer.Ordinal)
            .ToArray();

        Assert.Empty(overlap);
    }

    [Fact]
    public void CashierPermissionsDoNotIncludeManagementPermissions()
    {
        Assert.DoesNotContain(PermissionConstants.UsersManage, PermissionConstants.CashierPermissions);
        Assert.DoesNotContain(PermissionConstants.OrdersRefund, PermissionConstants.CashierPermissions);
        Assert.DoesNotContain(PermissionConstants.BillingManage, PermissionConstants.CashierPermissions);
    }

    [Fact]
    public void TenantOwnerHasAllTenantPermissions()
    {
        var missing = PermissionConstants.TenantPermissions
            .Except(PermissionConstants.TenantOwnerPermissions, StringComparer.Ordinal)
            .ToArray();

        Assert.Empty(missing);
    }
}
