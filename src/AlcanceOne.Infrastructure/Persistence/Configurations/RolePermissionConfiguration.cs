using AlcanceOne.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("RolePermissions");
        builder.HasKey(mapping => mapping.Id);

        builder.Property(mapping => mapping.RoleId).IsRequired();
        builder.Property(mapping => mapping.PermissionId).IsRequired();

        builder.Property(mapping => mapping.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.HasIndex(mapping => new { mapping.RoleId, mapping.PermissionId }).IsUnique();
        builder.HasIndex(mapping => mapping.TenantId);
        builder.HasIndex(mapping => mapping.PermissionId);
    }
}
