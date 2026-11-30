using AlcanceOne.Domain.Common;

namespace AlcanceOne.Domain.MultiTenancy;

public sealed class Tenant : BaseEntity<Guid>, IAuditableEntity, ISoftDeletable
{
    private Tenant()
    {
    }

    public string Name { get; private set; } = default!;

    public string Slug { get; private set; } = default!;

    public TenantStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }

    public static Tenant Create(string name, string slug)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Tenant name cannot be empty.", nameof(name));
        }

        return new Tenant
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Slug = SlugRules.Normalize(slug, nameof(slug)),
            Status = TenantStatus.Active,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Tenant name cannot be empty.", nameof(name));
        }

        Name = name.Trim();
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void ChangeSlug(string slug)
    {
        Slug = SlugRules.Normalize(slug, nameof(slug));
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void SetStatus(TenantStatus status)
    {
        Status = status;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        DeletedAtUtc = DateTimeOffset.UtcNow;
        UpdatedAtUtc = DeletedAtUtc;
    }
}
