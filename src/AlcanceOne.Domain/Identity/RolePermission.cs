using AlcanceOne.Domain.Common;

namespace AlcanceOne.Domain.Identity;

public sealed class RolePermission : BaseEntity<Guid>
{
    private RolePermission()
    {
    }

    public Guid RoleId { get; private set; }

    public Guid PermissionId { get; private set; }

    public PermissionScope Scope { get; private set; }

    public Guid? TenantId { get; private set; }

    public static RolePermission Create(
        Guid roleId,
        Guid permissionId,
        PermissionScope scope,
        Guid? tenantId)
    {
        if (roleId == Guid.Empty)
        {
            throw new ArgumentException("Role id cannot be empty.", nameof(roleId));
        }

        if (permissionId == Guid.Empty)
        {
            throw new ArgumentException("Permission id cannot be empty.", nameof(permissionId));
        }

        if (scope == PermissionScope.Tenant && (tenantId is null || tenantId == Guid.Empty))
        {
            throw new ArgumentException("Tenant role permissions require a tenant id.", nameof(tenantId));
        }

        if (scope == PermissionScope.Vendor && tenantId is not null)
        {
            throw new ArgumentException("Vendor role permissions must not carry a tenant id.", nameof(tenantId));
        }

        return new RolePermission
        {
            Id = Guid.NewGuid(),
            RoleId = roleId,
            PermissionId = permissionId,
            Scope = scope,
            TenantId = tenantId
        };
    }
}
