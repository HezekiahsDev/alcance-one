using AlcanceOne.Application.Authorization;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AlcanceOne.Infrastructure.Authorization;

public sealed class PermissionService : IPermissionService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _dbContext;
    private readonly IdentityLookup _identityLookup;
    private readonly IMemoryCache _cache;

    public PermissionService(
        AppDbContext dbContext,
        IdentityLookup identityLookup,
        IMemoryCache cache)
    {
        _dbContext = dbContext;
        _identityLookup = identityLookup;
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

        // Permissions belong to the user, not the request, so the user and their roles are
        // read past the request's tenant filter (constrained to the user's own scope).
        var user = await _identityLookup.FindUserByIdAsync(userId, cancellationToken);

        if (user is null || user.Status != AlcanceOne.Domain.Identity.UserStatus.Active)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var roleIds = (await _identityLookup.GetRolesAsync(user, cancellationToken))
            .Select(role => role.Id)
            .ToList();

        if (roleIds.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var expectedScope = user.Scope == UserScope.Vendor
            ? PermissionScope.Vendor
            : PermissionScope.Tenant;

        // Cached per user, so bypass the request-scoped RolePermission filter (which returns
        // nothing when the request has no scope) and constrain to the user's tenant explicitly.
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
