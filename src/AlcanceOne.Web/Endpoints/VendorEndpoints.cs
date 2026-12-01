using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Web.Endpoints;

public static class VendorEndpoints
{
    public static IEndpointRouteBuilder MapVendorEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/vendor/tenants", async (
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

            return Results.Ok(tenants);
        })
        .RequireAuthorization(AuthorizationPolicies.CanManagePlatformTenants)
        .WithTags("Vendor")
        .WithName("ListVendorTenants");

        return endpoints;
    }
}
