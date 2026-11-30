using System.Security.Claims;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.Identity;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace AlcanceOne.Web.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth")
            .WithTags("Auth");

        group.MapPost("/login", async (
            LoginRequest request,
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            IAccessTokenService accessTokenService,
            IRefreshTokenService refreshTokenService,
            IAuditService auditService,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await userManager.FindByEmailAsync(email);

            if (user is null ||
                user.Status != AlcanceOne.Domain.Identity.UserStatus.Active)
            {
                return Results.Unauthorized();
            }

            var passwordCheck = await signInManager.CheckPasswordSignInAsync(
                user,
                request.Password,
                lockoutOnFailure: false);

            if (!passwordCheck.Succeeded)
            {
                return Results.Unauthorized();
            }

            var roles = (await userManager.GetRolesAsync(user)).ToArray();
            var tokenUser = ToTokenUser(user);

            var accessToken = accessTokenService.CreateAccessToken(tokenUser, roles);
            var refreshToken = await refreshTokenService.IssueAsync(
                user.Id,
                httpContext.Connection.RemoteIpAddress?.ToString(),
                cancellationToken);

            await auditService.WriteAsync(
                new AuditEntry(
                    user.Scope,
                    user.TenantId,
                    user.Id,
                    "auth.login",
                    "ApplicationUser",
                    user.Id.ToString(),
                    new { email = user.Email }),
                cancellationToken);

            var response = new LoginResponse(
                new TokenPair(
                    accessToken,
                    refreshToken.Token,
                    accessTokenService.GetAccessTokenExpiry()),
                new UserInfo(
                    user.Id,
                    user.Email ?? user.UserName ?? email,
                    user.DisplayName,
                    user.Scope,
                    user.TenantId,
                    roles));

            return Results.Ok(response);
        })
        .AllowAnonymous()
        .WithName("Login");

        group.MapPost("/refresh", async (
            RefreshRequest request,
            IRefreshTokenService refreshTokenService,
            IAccessTokenService accessTokenService,
            UserManager<ApplicationUser> userManager,
            IAuditService auditService,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var rotation = await refreshTokenService.RotateAsync(
                    request.RefreshToken,
                    httpContext.Connection.RemoteIpAddress?.ToString(),
                    cancellationToken);

                var user = await userManager.FindByIdAsync(rotation.UserId.ToString());

                if (user is null ||
                    user.Status != AlcanceOne.Domain.Identity.UserStatus.Active)
                {
                    return Results.Unauthorized();
                }

                var roles = (await userManager.GetRolesAsync(user)).ToArray();
                var accessToken = accessTokenService.CreateAccessToken(ToTokenUser(user), roles);

                await auditService.WriteAsync(
                    new AuditEntry(
                        user.Scope,
                        user.TenantId,
                        user.Id,
                        "auth.refresh",
                        "RefreshToken",
                        null,
                        new { email = user.Email }),
                    cancellationToken);

                return Results.Ok(new TokenPair(
                    accessToken,
                    rotation.Token.Token,
                    accessTokenService.GetAccessTokenExpiry()));
            }
            catch (UnauthorizedAccessException)
            {
                return Results.Unauthorized();
            }
        })
        .AllowAnonymous()
        .WithName("RefreshToken");

        group.MapPost("/logout", async (
            RefreshRequest request,
            IRefreshTokenService refreshTokenService,
            IAuditService auditService,
            ITenantContext tenantContext,
            CancellationToken cancellationToken) =>
        {
            await refreshTokenService.RevokeAsync(request.RefreshToken, cancellationToken);

            if (tenantContext.Scope != AlcanceOne.Domain.Common.UserScope.None &&
                tenantContext.UserId.HasValue)
            {
                await auditService.WriteAsync(
                    new AuditEntry(
                        tenantContext.Scope,
                        tenantContext.TenantId,
                        tenantContext.UserId,
                        "auth.logout",
                        "RefreshToken",
                        null),
                    cancellationToken);
            }

            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithName("Logout");

        group.MapGet("/me", async (
            ClaimsPrincipal principal,
            IPermissionService permissionService,
            ITenantContext tenantContext,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.UserId is null)
            {
                return Results.Unauthorized();
            }

            var permissions = (await permissionService.GetPermissionsAsync(
                    tenantContext.UserId.Value,
                    cancellationToken))
                .OrderBy(permission => permission)
                .ToArray();

            var roles = principal.FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value)
                .OrderBy(role => role)
                .ToArray();

            return Results.Ok(new CurrentUserResponse(
                tenantContext.UserId.Value,
                principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
                principal.FindFirstValue("name") ?? string.Empty,
                tenantContext.Scope,
                tenantContext.TenantId,
                roles,
                permissions));
        })
        .RequireAuthorization()
        .WithName("CurrentUser");

        return endpoints;
    }

    private static TokenUser ToTokenUser(ApplicationUser user) =>
        new(
            user.Id,
            user.Email ?? user.UserName ?? string.Empty,
            user.DisplayName,
            user.Scope,
            user.TenantId,
            user.Status);
}
