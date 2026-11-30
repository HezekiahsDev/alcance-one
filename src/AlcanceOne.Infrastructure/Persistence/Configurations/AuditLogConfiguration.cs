using AlcanceOne.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AlcanceOne.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(log => log.Id);

        builder.Property(log => log.Scope)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(log => log.Action)
            .HasMaxLength(120)
            .IsRequired();

        builder.Property(log => log.EntityType).HasMaxLength(120);
        builder.Property(log => log.EntityId).HasMaxLength(120);
        builder.Property(log => log.Metadata).HasColumnType("jsonb");

        builder.HasIndex(log => log.TenantId);
        builder.HasIndex(log => log.ActorUserId);
        builder.HasIndex(log => log.CreatedAtUtc);
    }
}
