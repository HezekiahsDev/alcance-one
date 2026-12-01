using System.Security.Claims;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.Identity;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using AlcanceOne.Web.Auth;
using AlcanceOne.Web.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Web.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth")
            .WithTags("Auth");

        group.MapPost("/login", async Task<Results<Ok<LoginResponse>, UnauthorizedHttpResult>> (
            LoginRequest request,
            SignInManager<ApplicationUser> signInManager,
            IdentityLookup identityLookup,
            IAccessTokenService accessTokenService,
            IRefreshTokenService refreshTokenService,
            IAuditService auditService,
            AppDbContext dbContext,
            ILoggerFactory loggerFactory,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var email = request.Email.Trim().ToLowerInvariant();
            // Sign-in happens before any tenant is known: look the user up past the filter.
            var user = await identityLookup.FindUserByEmailAsync(email, cancellationToken);

            if (user is null)
            {
                // No user to attach an audit row to; log without the submitted email (PII).
                loggerFactory.CreateLogger(nameof(AuthEndpoints))
                    .LogWarning("Login failed for unknown account from {RemoteIp}.",
                        httpContext.Connection.RemoteIpAddress);
                return TypedResults.Unauthorized();
            }

            if (user.Status != AlcanceOne.Domain.Identity.UserStatus.Active)
            {
                await WriteLoginFailureAsync(auditService, user, "inactive", cancellationToken);
                return TypedResults.Unauthorized();
            }

            // lockoutOnFailure counts failures and locks the account after
            // Identity's Lockout.MaxFailedAccessAttempts (configured in Program.cs).
            var passwordCheck = await signInManager.CheckPasswordSignInAsync(
                user,
                request.Password,
                lockoutOnFailure: true);

            if (!passwordCheck.Succeeded)
            {
                // Same 401 for wrong password and locked out, so the response does not
                // reveal which accounts exist or are locked; the audit row records it.
                await WriteLoginFailureAsync(
                    auditService,
                    user,
                    passwordCheck.IsLockedOut ? "locked_out" : "invalid_password",
                    cancellationToken);
                return TypedResults.Unauthorized();
            }

            // Checked after the password so failures still count toward lockout.
            if (!await HasActiveScopeAsync(dbContext, user, cancellationToken))
            {
                await WriteLoginFailureAsync(auditService, user, "tenant_inactive", cancellationToken);
                return TypedResults.Unauthorized();
            }

            var roles = await GetRoleNamesAsync(identityLookup, user, cancellationToken);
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

            RefreshTokenCookie.Set(httpContext.Response, refreshToken.Token, refreshToken.ExpiresAtUtc);

            var response = new LoginResponse(
                new AccessTokenResponse(accessToken, accessTokenService.GetAccessTokenExpiry()),
                new UserInfo(
                    user.Id,
                    user.Email ?? user.UserName ?? email,
                    user.DisplayName,
                    user.Scope,
                    user.TenantId,
                    roles));

            return TypedResults.Ok(response);
        })
        .AllowAnonymous()
        .RequireRateLimiting(AuthRateLimiting.PolicyName)
        .Produces(StatusCodes.Status401Unauthorized)
        .WithName("Login");

        group.MapPost("/refresh", async Task<Results<Ok<AccessTokenResponse>, UnauthorizedHttpResult>> (
            IRefreshTokenService refreshTokenService,
            IAccessTokenService accessTokenService,
            IdentityLookup identityLookup,
            IAuditService auditService,
            AppDbContext dbContext,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var presentedToken = RefreshTokenCookie.Read(httpContext.Request);

            if (presentedToken is null)
            {
                return TypedResults.Unauthorized();
            }

            try
            {
                var rotation = await refreshTokenService.RotateAsync(
                    presentedToken,
                    httpContext.Connection.RemoteIpAddress?.ToString(),
                    cancellationToken);

                var user = await identityLookup.FindUserByIdAsync(rotation.UserId, cancellationToken);

                if (user is null ||
                    user.Status != AlcanceOne.Domain.Identity.UserStatus.Active ||
                    !await HasActiveScopeAsync(dbContext, user, cancellationToken))
                {
                    // The rotated token is never returned; revoke it so the session ends here.
                    await refreshTokenService.RevokeAsync(rotation.Token.Token, cancellationToken);
                    RefreshTokenCookie.Clear(httpContext.Response);
                    return TypedResults.Unauthorized();
                }

                var roles = await GetRoleNamesAsync(identityLookup, user, cancellationToken);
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

                RefreshTokenCookie.Set(httpContext.Response, rotation.Token.Token, rotation.Token.ExpiresAtUtc);

                return TypedResults.Ok(new AccessTokenResponse(
                    accessToken,
                    accessTokenService.GetAccessTokenExpiry()));
            }
            catch (UnauthorizedAccessException)
            {
                // Invalid, expired or reused token: drop the cookie so the client stops retrying.
                RefreshTokenCookie.Clear(httpContext.Response);
                return TypedResults.Unauthorized();
            }
        })
        .AllowAnonymous()
        .RequireRateLimiting(AuthRateLimiting.PolicyName)
        .Produces(StatusCodes.Status401Unauthorized)
        .WithName("RefreshToken");

        group.MapPost("/logout", async Task<NoContent> (
            IRefreshTokenService refreshTokenService,
            IAuditService auditService,
            ITenantContext tenantContext,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            if (RefreshTokenCookie.Read(httpContext.Request) is { } presentedToken)
            {
                await refreshTokenService.RevokeAsync(presentedToken, cancellationToken);
            }

            RefreshTokenCookie.Clear(httpContext.Response);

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

            return TypedResults.NoContent();
        })
        .RequireAuthorization()
        .Produces(StatusCodes.Status401Unauthorized)
        .WithName("Logout");

        group.MapGet("/me", async Task<Results<Ok<CurrentUserResponse>, UnauthorizedHttpResult>> (
            ClaimsPrincipal principal,
            IPermissionService permissionService,
            ITenantContext tenantContext,
            CancellationToken cancellationToken) =>
        {
            if (tenantContext.UserId is null)
            {
                return TypedResults.Unauthorized();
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

            return TypedResults.Ok(new CurrentUserResponse(
                tenantContext.UserId.Value,
                principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty,
                principal.FindFirstValue("name") ?? string.Empty,
                tenantContext.Scope,
                tenantContext.TenantId,
                roles,
                permissions));
        })
        .RequireAuthorization()
        .Produces(StatusCodes.Status401Unauthorized)
        .WithName("CurrentUser");

        return endpoints;
    }

    /// <summary>
    /// Vendor users are always eligible; tenant users only while their tenant is
    /// active and not deleted. Any other scope is never eligible for tokens.
    /// </summary>
    private static Task<bool> HasActiveScopeAsync(
        AppDbContext dbContext,
        ApplicationUser user,
        CancellationToken cancellationToken) =>
        user.Scope switch
        {
            UserScope.Vendor => Task.FromResult(true),
            UserScope.Tenant when user.TenantId is not null => dbContext.Tenants
                .IgnoreQueryFilters()
                .AnyAsync(
                    tenant => tenant.Id == user.TenantId &&
                              tenant.Status == TenantStatus.Active &&
                              !tenant.IsDeleted,
                    cancellationToken),
            _ => Task.FromResult(false)
        };

    private static async Task<string[]> GetRoleNamesAsync(
        IdentityLookup identityLookup,
        ApplicationUser user,
        CancellationToken cancellationToken) =>
        (await identityLookup.GetRolesAsync(user, cancellationToken))
            .Select(role => role.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static Task WriteLoginFailureAsync(
        IAuditService auditService,
        ApplicationUser user,
        string reason,
        CancellationToken cancellationToken) =>
        auditService.WriteAsync(
            new AuditEntry(
                user.Scope,
                user.TenantId,
                user.Id,
                "auth.login_failed",
                "ApplicationUser",
                user.Id.ToString(),
                new { reason }),
            cancellationToken);

    private static TokenUser ToTokenUser(ApplicationUser user) =>
        new(
            user.Id,
            user.Email ?? user.UserName ?? string.Empty,
            user.DisplayName,
            user.Scope,
            user.TenantId,
            user.Status);
}
