using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using Microsoft.AspNetCore.Authorization;

namespace AlcanceOne.Web.Authorization;

public sealed class TenantScopeHandler : AuthorizationHandler<TenantScopeRequirement>
{
    private readonly ITenantContext _tenantContext;

    public TenantScopeHandler(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        TenantScopeRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            _tenantContext.Scope == UserScope.Tenant &&
            _tenantContext.TenantId.HasValue)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
