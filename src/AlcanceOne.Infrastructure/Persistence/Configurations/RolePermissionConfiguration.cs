using AlcanceOne.Domain.Identity;
using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions", table => table.HasCheckConstraint(
            ScopeConstraints.RolePermissionScopeTenant,
            ScopeConstraints.ScopeMatchesTenantSql));
        builder.HasKey(mapping => mapping.Id);

        builder.Property(mapping => mapping.RoleId).IsRequired();
        builder.Property(mapping => mapping.PermissionId).IsRequired();

        builder.Property(mapping => mapping.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.HasIndex(mapping => new { mapping.RoleId, mapping.PermissionId }).IsUnique();
        builder.HasIndex(mapping => mapping.TenantId);
        builder.HasIndex(mapping => mapping.PermissionId);

        // A role's mappings go with it; a permission still granted to a role cannot be
        // deleted; a tenant with mappings cannot be hard-deleted (tenants are soft-deleted).
        builder.HasOne<ApplicationRole>()
            .WithMany()
            .HasForeignKey(mapping => mapping.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Permission>()
            .WithMany()
            .HasForeignKey(mapping => mapping.PermissionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(mapping => mapping.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
