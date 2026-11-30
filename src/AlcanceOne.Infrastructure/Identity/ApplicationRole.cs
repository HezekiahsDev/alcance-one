using AlcanceOne.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class ApplicationRole : IdentityRole<Guid>
{
    public UserScope Scope { get; set; }

    public Guid? TenantId { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public string? Description { get; set; }
}
