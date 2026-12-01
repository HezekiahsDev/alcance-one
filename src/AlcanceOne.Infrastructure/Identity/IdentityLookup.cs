using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Infrastructure.Identity;

/// <summary>
/// The one sanctioned way to read users and roles outside the request's tenant filter.
/// Sign-in, token refresh and permission resolution need a user before any tenant is
/// known, so they cannot go through the filtered <see cref="UserManager{TUser}"/>
/// lookups. Every role result is constrained to the user's own scope and tenant.
/// </summary>
/// <remarks>
/// Returned users are tracked by the request's <see cref="AppDbContext"/>, so
/// <see cref="UserManager{TUser}"/> and <see cref="SignInManager{TUser}"/> can update
/// them (lockout counters, password rehash) as usual.
/// </remarks>
public sealed class IdentityLookup
{
    private readonly AppDbContext _dbContext;
    private readonly ILookupNormalizer _normalizer;

    public IdentityLookup(AppDbContext dbContext, ILookupNormalizer normalizer)
    {
        _dbContext = dbContext;
        _normalizer = normalizer;
    }

    public Task<ApplicationUser?> FindUserByEmailAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = _normalizer.NormalizeEmail(email);

        // NormalizedEmail is unique platform-wide (EmailIndex), so this is unambiguous.
        return _dbContext.Users
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken);
    }

    public Task<ApplicationUser?> FindUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        _dbContext.Users
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

    /// <summary>
    /// The user's roles, limited to roles in the user's own scope and tenant. A link to
    /// any other role (which the schema alone does not prevent) is ignored.
    /// </summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> GetRolesAsync(
        ApplicationUser user,
        CancellationToken cancellationToken = default)
    {
        if (user.Scope is not (UserScope.Tenant or UserScope.Vendor))
        {
            return [];
        }

        var roleTenantId = user.Scope == UserScope.Tenant ? user.TenantId : null;

        var roles = await _dbContext.UserRoles
            .Where(link => link.UserId == user.Id)
            .Join(
                _dbContext.Roles.IgnoreQueryFilters(),
                link => link.RoleId,
                role => role.Id,
                (_, role) => role)
            .Where(role => role.Scope == user.Scope && role.TenantId == roleTenantId)
            .Select(role => new { role.Id, role.Name })
            .ToListAsync(cancellationToken);

        return roles.Select(role => (role.Id, role.Name ?? string.Empty)).ToList();
    }
}
