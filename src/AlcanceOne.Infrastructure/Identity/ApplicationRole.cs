using AlcanceOne.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class ApplicationRole : IdentityRole<Guid>
{
    public UserScope Scope { get; set; }

    public Guid? TenantId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Stable identifier for seeded base roles (for example <c>TenantOwner</c>), unique per
    /// tenant. Null for custom roles. Seeding finds base roles by this key, never by
    /// <see cref="IdentityRole{TKey}.Name"/> (which embeds the tenant slug at creation time)
    /// or <see cref="DisplayName"/> (which tenants may rename).
    /// </summary>
    public string? SystemRoleKey { get; set; }

    public string? Description { get; set; }
}
