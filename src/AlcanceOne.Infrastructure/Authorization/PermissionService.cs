using AlcanceOne.Application.Authorization;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AlcanceOne.Infrastructure.Authorization;

public sealed class PermissionService : IPermissionService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IMemoryCache _cache;

    public PermissionService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IMemoryCache cache)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _roleManager = roleManager;
        _cache = cache;
    }

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = $"permissions:user:{userId}";

        if (_cache.TryGetValue(cacheKey, out HashSet<string>? cached) && cached is not null)
        {
            return cached;
        }

        var user = await _userManager.FindByIdAsync(userId.ToString());

        if (user is null || user.Status != AlcanceOne.Domain.Identity.UserStatus.Active)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var roleNames = await _userManager.GetRolesAsync(user);

        if (roleNames.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var roleIds = await _roleManager.Roles
            .Where(role => roleNames.Contains(role.Name!))
            .Select(role => role.Id)
            .ToListAsync(cancellationToken);

        var expectedScope = user.Scope == UserScope.Vendor
            ? PermissionScope.Vendor
            : PermissionScope.Tenant;

        // Permissions belong to the user, not the request, and the result is cached per
        // user. So bypass the request-scoped query filter (which returns nothing when the
        // request has no scope) and constrain to the user's own scope and tenant explicitly.
        var expectedTenantId = user.Scope == UserScope.Tenant ? user.TenantId : null;

        var keys = await _dbContext.RolePermissions
            .IgnoreQueryFilters()
            .Where(mapping => roleIds.Contains(mapping.RoleId) &&
                              mapping.Scope == expectedScope &&
                              mapping.TenantId == expectedTenantId)
            .Join(
                _dbContext.Permissions,
                mapping => mapping.PermissionId,
                permission => permission.Id,
                (_, permission) => permission.Key)
            .Distinct()
            .ToListAsync(cancellationToken);

        var permissions = new HashSet<string>(keys, StringComparer.Ordinal);

        _cache.Set(cacheKey, permissions, CacheDuration);

        return permissions;
    }

    public async Task<bool> HasPermissionAsync(
        Guid userId,
        string permissionKey,
        CancellationToken cancellationToken = default)
    {
        var permissions = await GetPermissionsAsync(userId, cancellationToken);
        return permissions.Contains(permissionKey);
    }

    public void Invalidate(Guid userId)
    {
        _cache.Remove($"permissions:user:{userId}");
    }
}
