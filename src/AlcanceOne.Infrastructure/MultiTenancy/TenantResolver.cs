using System.Net;
using System.Security.Claims;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Infrastructure.MultiTenancy;

public sealed class TenantResolver : ITenantResolver
{
    private readonly AppDbContext _dbContext;

    public TenantResolver(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TenantResolutionResult> ResolveAsync(
        TenantResolutionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.IsApiRequest || request.User?.Identity?.IsAuthenticated == true)
        {
            return await ResolveFromClaimsAsync(request.User, cancellationToken);
        }

        return await ResolveFromStorefrontAsync(request.Host, request.Path, cancellationToken);
    }

    private static TenantResolutionResult ResolveFromClaims(ClaimsPrincipal? user)
    {
        if (user is null || user.Identity?.IsAuthenticated != true)
        {
            return TenantResolutionResult.None;
        }

        var scopeValue = user.FindFirst(ClaimConstants.Scope)?.Value;

        // Only staff scopes can come from a token; Storefront is never a user scope.
        if (!Enum.TryParse<UserScope>(scopeValue, ignoreCase: true, out var scope) ||
            scope is not (UserScope.Tenant or UserScope.Vendor))
        {
            return TenantResolutionResult.None;
        }

        var subject =
            user.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
            user.FindFirst("sub")?.Value;

        if (!Guid.TryParse(subject, out var userId) || userId == Guid.Empty)
        {
            return TenantResolutionResult.None;
        }

        if (scope == UserScope.Vendor)
        {
            return TenantResolutionResult.ForVendor(userId);
        }

        if (!Guid.TryParse(user.FindFirst(ClaimConstants.TenantId)?.Value, out var tenantId) ||
            tenantId == Guid.Empty)
        {
            return TenantResolutionResult.None;
        }

        Guid? storeId = Guid.TryParse(user.FindFirst(ClaimConstants.StoreId)?.Value, out var parsedStoreId)
            ? parsedStoreId
            : null;

        return TenantResolutionResult.ForTenant(tenantId, userId, storeId);
    }

    private async Task<TenantResolutionResult> ResolveFromClaimsAsync(
        ClaimsPrincipal? user,
        CancellationToken cancellationToken)
    {
        var result = ResolveFromClaims(user);

        if (result.Scope != UserScope.Tenant || result.TenantId is null)
        {
            return result;
        }

        var tenantExists = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .AnyAsync(
                tenant => tenant.Id == result.TenantId &&
                          tenant.Status == TenantStatus.Active &&
                          !tenant.IsDeleted,
                cancellationToken);

        return tenantExists ? result : TenantResolutionResult.None;
    }

    private async Task<TenantResolutionResult> ResolveFromStorefrontAsync(
        string? host,
        string? path,
        CancellationToken cancellationToken)
    {
        var slug = ExtractStorefrontSlug(host, path);

        if (slug is null)
        {
            return TenantResolutionResult.None;
        }

        var tenantId = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .Where(tenant => tenant.Slug == slug &&
                             tenant.Status == TenantStatus.Active &&
                             !tenant.IsDeleted)
            .Select(tenant => (Guid?)tenant.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return tenantId is null
            ? TenantResolutionResult.None
            : TenantResolutionResult.ForStorefront(tenantId.Value);
    }

    private static string? ExtractStorefrontSlug(string? host, string? path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (segments.Length >= 2 &&
                string.Equals(segments[0], "s", StringComparison.OrdinalIgnoreCase))
            {
                return TryNormalizeSlug(segments[1]);
            }
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            return null;
        }

        var hostName = host.Split(':')[0].Trim().ToLowerInvariant();

        if (hostName == "localhost" || IPAddress.TryParse(hostName, out _))
        {
            return null;
        }

        var firstLabel = hostName.Split('.')[0];

        return firstLabel is "www" or "app" or "api" or "admin"
            ? null
            : TryNormalizeSlug(firstLabel);
    }

    private static string? TryNormalizeSlug(string value)
    {
        try
        {
            return AlcanceOne.Domain.Common.SlugRules.Normalize(value);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
