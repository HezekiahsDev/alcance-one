using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.Property(user => user.TenantId);
        builder.HasIndex(user => user.TenantId);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(user => user.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(table => table.HasCheckConstraint(
            ScopeConstraints.UserScopeTenant,
            ScopeConstraints.ScopeMatchesTenantSql));

        // Identity creates EmailIndex as non-unique, and RequireUniqueEmail is only
        // checked in application code (which tenant query filters would narrow). Login
        // looks users up by email alone, so email must be unique platform-wide.
        builder.HasIndex(user => user.NormalizedEmail)
            .HasDatabaseName("EmailIndex")
            .IsUnique();

        builder.Property(user => user.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(user => user.Status)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(user => user.FirstName).HasMaxLength(100);
        builder.Property(user => user.LastName).HasMaxLength(100);

        builder.Ignore(user => user.DisplayName);
    }
}
