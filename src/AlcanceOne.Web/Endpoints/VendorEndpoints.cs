using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Web.Endpoints;

public static class VendorEndpoints
{
    public static IEndpointRouteBuilder MapVendorEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/vendor/tenants", async Task<Ok<List<TenantSummary>>> (
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var tenants = await dbContext.Tenants
                .IgnoreQueryFilters()
                // IgnoreQueryFilters also drops the soft-delete filter, so re-apply it.
                .Where(tenant => !tenant.IsDeleted)
                .OrderBy(tenant => tenant.Name)
                .Select(tenant => new TenantSummary(
                    tenant.Id,
                    tenant.Name,
                    tenant.Slug,
                    tenant.Status.ToString(),
                    tenant.CreatedAtUtc))
                .ToListAsync(cancellationToken);

            return TypedResults.Ok(tenants);
        })
        .RequireAuthorization(AuthorizationPolicies.CanManagePlatformTenants)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .WithTags("Vendor")
        .WithName("ListVendorTenants");

        return endpoints;
    }
}
