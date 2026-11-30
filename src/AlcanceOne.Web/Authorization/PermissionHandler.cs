using System.Security.Claims;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using Microsoft.AspNetCore.Authorization;

namespace AlcanceOne.Web.Authorization;

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly IPermissionService _permissionService;
    private readonly ITenantContext _tenantContext;

    public PermissionHandler(
        IPermissionService permissionService,
        ITenantContext tenantContext)
    {
        _permissionService = permissionService;
        _tenantContext = tenantContext;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        var userId = _tenantContext.UserId;

        if (userId is null &&
            Guid.TryParse(context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var parsedUserId))
        {
            userId = parsedUserId;
        }

        if (userId is null || userId == Guid.Empty)
        {
            return;
        }

        if (await _permissionService.HasPermissionAsync(userId.Value, requirement.PermissionKey))
        {
            context.Succeed(requirement);
        }
    }
}
