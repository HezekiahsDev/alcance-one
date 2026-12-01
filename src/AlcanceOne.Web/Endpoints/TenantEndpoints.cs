using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Web.Endpoints;

public static class TenantEndpoints
{
    public static IEndpointRouteBuilder MapTenantEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/tenant/stores", async Task<Results<Ok<List<StoreSummary>>, ForbidHttpResult>> (
            AppDbContext dbContext,
            ITenantContext tenantContext,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.Scope != AlcanceOne.Domain.Common.UserScope.Tenant ||
                tenantContext.TenantId is null)
            {
                return TypedResults.Forbid();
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

            return TypedResults.Ok(stores);
        })
        .RequireAuthorization(AuthorizationPolicies.CanReadStores)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .WithTags("Tenant")
        .WithName("ListTenantStores");

        return endpoints;
    }
}
