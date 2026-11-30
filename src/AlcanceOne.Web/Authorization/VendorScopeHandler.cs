using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using Microsoft.AspNetCore.Authorization;

namespace AlcanceOne.Web.Authorization;

public sealed class VendorScopeHandler : AuthorizationHandler<VendorScopeRequirement>
{
    private readonly ITenantContext _tenantContext;

    public VendorScopeHandler(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        VendorScopeRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            _tenantContext.Scope == UserScope.Vendor)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
