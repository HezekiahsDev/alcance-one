using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;
using Microsoft.AspNetCore.Identity;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public Guid? TenantId { get; set; }

    public UserScope Scope { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Active;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public string DisplayName =>
        string.IsNullOrWhiteSpace($"{FirstName} {LastName}".Trim()) ? Email ?? UserName ?? Id.ToString() : $"{FirstName} {LastName}".Trim();
}
