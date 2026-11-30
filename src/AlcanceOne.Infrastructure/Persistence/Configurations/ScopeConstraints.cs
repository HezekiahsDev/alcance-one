namespace AlcanceOne.Infrastructure.Persistence.Configurations;

/// <summary>
/// Database check constraints pairing a scope with its tenant. Values are the stored
/// enum integers, identical for <c>UserScope</c> and <c>PermissionScope</c>:
/// 1 = Tenant (must have a TenantId), 2 = Vendor (must not). Any other scope value,
/// such as None or Storefront, is rejected.
/// </summary>
internal static class ScopeConstraints
{
    public const string ScopeMatchesTenantSql =
        "(\"Scope\" = 1 AND \"TenantId\" IS NOT NULL) OR (\"Scope\" = 2 AND \"TenantId\" IS NULL)";

    public const string UserScopeTenant = "CK_AspNetUsers_ScopeTenant";
    public const string RoleScopeTenant = "CK_AspNetRoles_ScopeTenant";
    public const string RolePermissionScopeTenant = "CK_RolePermissions_ScopeTenant";
}
