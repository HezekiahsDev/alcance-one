using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Web.Endpoints;

public static class TenantEndpoints
{
    public static IEndpointRouteBuilder MapTenantEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/tenant/stores", async (
            AppDbContext dbContext,
            ITenantContext tenantContext,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.Scope != AlcanceOne.Domain.Common.UserScope.Tenant ||
                tenantContext.TenantId is null)
            {
                return Results.Forbid();
            }

            var stores = await dbContext.Stores
                .OrderBy(store => store.Name)
                .Select(store => new StoreSummary(
                    store.Id,
                    store.TenantId,
                    store.Name,
                    store.Slug,
                    store.CurrencyCode,
                    store.TimeZoneId))
                .ToListAsync(cancellationToken);

            return Results.Ok(stores);
        })
        .RequireAuthorization(AuthorizationPolicies.CanManageTenantSettings)
        .WithTags("Tenant")
        .WithName("ListTenantStores");

        return endpoints;
    }
}
