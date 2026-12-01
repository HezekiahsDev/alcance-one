using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationRoleConfiguration : IEntityTypeConfiguration<ApplicationRole>
{
    public void Configure(EntityTypeBuilder<ApplicationRole> builder)
    {
        builder.Property(role => role.TenantId);
        builder.HasIndex(role => role.TenantId);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(role => role.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(table => table.HasCheckConstraint(
            ScopeConstraints.RoleScopeTenant,
            ScopeConstraints.ScopeMatchesTenantSql));

        builder.Property(role => role.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(role => role.DisplayName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(role => role.Description).HasMaxLength(300);

        builder.Property(role => role.SystemRoleKey).HasMaxLength(50);

        // One base role per key per tenant. NULLS NOT DISTINCT makes the vendor's
        // (TenantId IS NULL) base roles unique as well.
        builder.HasIndex(role => new { role.TenantId, role.SystemRoleKey })
            .IsUnique()
            .AreNullsDistinct(false)
            .HasFilter("\"SystemRoleKey\" IS NOT NULL");
    }
}
