namespace AlcanceOne.Application.Authorization;

public static class AuthorizationPolicies
{
    public const string TenantAccess = "TenantAccess";
    public const string VendorAccess = "VendorAccess";
    public const string CanManageUsers = "CanManageUsers";
    public const string CanManageTenantSettings = "CanManageTenantSettings";
    public const string CanReadStores = "CanReadStores";
    public const string CanReadAnalytics = "CanReadAnalytics";
    public const string CanExportAnalytics = "CanExportAnalytics";
    public const string CanManagePlatformTenants = "CanManagePlatformTenants";
    public const string CanReadPlatformAnalytics = "CanReadPlatformAnalytics";
}
