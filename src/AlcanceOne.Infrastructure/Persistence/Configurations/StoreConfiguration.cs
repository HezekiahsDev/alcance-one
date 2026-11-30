using AlcanceOne.Domain.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class StoreConfiguration : IEntityTypeConfiguration<Store>
{
    public void Configure(EntityTypeBuilder<Store> builder)
    {
        builder.ToTable("Stores");
        builder.HasKey(store => store.Id);

        builder.Property(store => store.TenantId).IsRequired();

        builder.Property(store => store.Name)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(store => store.Slug)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(store => store.CurrencyCode)
            .HasMaxLength(3)
            .IsRequired();

        builder.Property(store => store.TimeZoneId)
            .HasMaxLength(120)
            .IsRequired();

        builder.HasIndex(store => new { store.TenantId, store.Slug }).IsUnique();
        builder.HasIndex(store => store.TenantId);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(store => store.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
