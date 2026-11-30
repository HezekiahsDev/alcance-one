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

        builder.Property(role => role.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(role => role.DisplayName)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(role => role.Description).HasMaxLength(300);
    }
}
