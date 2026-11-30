using AlcanceOne.Domain.Common;

namespace AlcanceOne.Domain.MultiTenancy;

public sealed class Store : BaseEntity<Guid>, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private Store()
    {
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = default!;

    public string Slug { get; private set; } = default!;

    public string CurrencyCode { get; private set; } = default!;

    public string TimeZoneId { get; private set; } = default!;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAtUtc { get; set; }

    public static Store Create(
        Guid tenantId,
        string name,
        string slug,
        string currencyCode,
        string timeZoneId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Store must belong to a tenant.", nameof(tenantId));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Store name cannot be empty.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            throw new ArgumentException("Currency code cannot be empty.", nameof(currencyCode));
        }

        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            throw new ArgumentException("Time zone cannot be empty.", nameof(timeZoneId));
        }

        return new Store
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = name.Trim(),
            Slug = SlugRules.Normalize(slug, nameof(slug)),
            CurrencyCode = currencyCode.Trim().ToUpperInvariant(),
            TimeZoneId = timeZoneId.Trim(),
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Store name cannot be empty.", nameof(name));
        }

        Name = name.Trim();
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void ChangeSlug(string slug)
    {
        Slug = SlugRules.Normalize(slug, nameof(slug));
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        DeletedAtUtc = DateTimeOffset.UtcNow;
        UpdatedAtUtc = DeletedAtUtc;
    }
}
