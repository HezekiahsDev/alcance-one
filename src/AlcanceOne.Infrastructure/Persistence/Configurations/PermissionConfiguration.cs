using AlcanceOne.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");
        builder.HasKey(permission => permission.Id);

        builder.Property(permission => permission.Key)
            .HasMaxLength(120)
            .IsRequired();

        builder.HasIndex(permission => permission.Key).IsUnique();

        builder.Property(permission => permission.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(permission => permission.Description).HasMaxLength(300);
    }
}
