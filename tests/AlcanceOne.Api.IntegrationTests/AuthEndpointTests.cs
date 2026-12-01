using System.Net;
using System.Net.Http.Json;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlcanceOne.Api.IntegrationTests;

[Collection(Phase0Collection.Name)]
public sealed class AuthEndpointTests
{
    private readonly Phase0Fixture _fixture;

    public AuthEndpointTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Health_AllowsAnonymousRequests()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task TenantEndpoint_DeniesAnonymousRequests()
    {
        var client = _fixture.CreateClient();

        var response = await client.GetAsync("/api/tenant/stores");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ReturnsTenantOwnerClaimsAndPermissions()
    {
        var client = _fixture.CreateClient();
        var login = await Phase0TestHelpers.LoginAsync(
            client,
            _fixture.Data.OwnerAEmail,
            _fixture.Data.Password);

        Assert.Equal(UserScope.Tenant, login.User.Scope);
        Assert.Equal(_fixture.Data.TenantAId, login.User.TenantId);
        Assert.Contains("tenant-a.tenant-owner", login.User.Roles);

        var authenticatedClient = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);
        var currentUser = await authenticatedClient.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");

        Assert.NotNull(currentUser);
        Assert.Equal(UserScope.Tenant, currentUser.Scope);
        Assert.Equal(_fixture.Data.TenantAId, currentUser.TenantId);
        Assert.Contains(PermissionConstants.TenantSettingsManage, currentUser.Permissions);
        Assert.Contains(PermissionConstants.UsersManage, currentUser.Permissions);
        Assert.DoesNotContain(PermissionConstants.PlatformTenantsManage, currentUser.Permissions);
    }

    [Fact]
    public async Task Login_ReturnsVendorClaimsAndPermissions()
    {
        var client = _fixture.CreateClient();
        var login = await Phase0TestHelpers.LoginAsync(
            client,
            _fixture.Data.VendorEmail,
            _fixture.Data.Password);

        Assert.Equal(UserScope.Vendor, login.User.Scope);
        Assert.Null(login.User.TenantId);
        Assert.Contains("PlatformSuperAdmin", login.User.Roles);

        var authenticatedClient = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);
        var currentUser = await authenticatedClient.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");

        Assert.NotNull(currentUser);
        Assert.Equal(UserScope.Vendor, currentUser.Scope);
        Assert.Null(currentUser.TenantId);
        Assert.Contains(PermissionConstants.PlatformTenantsManage, currentUser.Permissions);
        Assert.DoesNotContain(PermissionConstants.TenantSettingsManage, currentUser.Permissions);
    }

    [Fact]
    public async Task Login_RejectsInvalidPassword()
    {
        var client = _fixture.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(_fixture.Data.OwnerAEmail, "WrongPassword123!"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_RotatesTokenAndRevokesFamilyOnReuse()
    {
        var client = _fixture.CreateClient();
        var login = await Phase0TestHelpers.LoginAsync(
            client,
            _fixture.Data.OwnerAEmail,
            _fixture.Data.Password);

        var firstRefresh = await Phase0TestHelpers.RefreshAsync(client, login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);

        var rotatedToken = Phase0TestHelpers.ReadRefreshCookie(firstRefresh);
        Assert.False(string.IsNullOrWhiteSpace(rotatedToken));
        Assert.NotEqual(login.RefreshToken, rotatedToken);

        var reused = await Phase0TestHelpers.RefreshAsync(client, login.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);

        var revokedFamily = await Phase0TestHelpers.RefreshAsync(client, rotatedToken!);
        Assert.Equal(HttpStatusCode.Unauthorized, revokedFamily.StatusCode);
    }

    [Fact]
    public async Task Login_LocksAccountAfterRepeatedFailures()
    {
        var email = await _fixture.CreateTenantAUserAsync("lockout");
        var client = _fixture.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var failed = await client.PostAsJsonAsync(
                "/api/auth/login",
                new LoginRequest(email, "WrongPassword123!"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // The correct password must now be rejected because the account is locked.
        var locked = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(email, _fixture.Data.Password));
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
    }

    [Fact]
    public async Task Refresh_IssuesAccessTokenWithTheUsersRoles()
    {
        var client = _fixture.CreateClient();
        var login = await Phase0TestHelpers.LoginAsync(client, _fixture.Data.OwnerAEmail, _fixture.Data.Password);

        var refresh = await Phase0TestHelpers.RefreshAsync(client, login.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var tokens = await refresh.Content.ReadFromJsonAsync<AccessTokenResponse>();
        Assert.NotNull(tokens);

        var refreshedClient = _fixture.CreateClient();
        refreshedClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        var currentUser = await refreshedClient.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");

        Assert.NotNull(currentUser);
        Assert.Contains("tenant-a.tenant-owner", currentUser.Roles);
        Assert.Contains(PermissionConstants.TenantSettingsManage, currentUser.Permissions);
    }

    [Fact]
    public async Task Login_IgnoresRoleLinksOutsideTheUsersTenant()
    {
        var email = await _fixture.CreateTenantAUserAsync("cross-link");
        var user = await _fixture.FindUserByEmailAsync(email);
        var tenantBOwnerRoleId = await _fixture.GetBaseRoleIdAsync(_fixture.Data.TenantBId, "TenantOwner");

        // The schema alone does not stop a tenant-A user being linked to a tenant-B role.
        using (var scope = _fixture.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.ExecuteSqlAsync(
                $"""INSERT INTO "AspNetUserRoles" ("UserId", "RoleId") VALUES ({user.Id}, {tenantBOwnerRoleId})""");
        }

        var login = await Phase0TestHelpers.LoginAsync(_fixture.CreateClient(), email, _fixture.Data.Password);
        Assert.DoesNotContain("tenant-b.tenant-owner", login.User.Roles);
        Assert.Contains("tenant-a.cashier", login.User.Roles);

        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);
        var currentUser = await client.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        Assert.NotNull(currentUser);
        Assert.DoesNotContain(PermissionConstants.UsersManage, currentUser.Permissions);
    }

    [Fact]
    public async Task Login_SetsRefreshTokenOnlyAsHttpOnlyStrictCookie()
    {
        var response = await _fixture.CreateClient().PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(_fixture.Data.OwnerAEmail, _fixture.Data.Password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Never in the body, so page script cannot read it.
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", body, StringComparison.OrdinalIgnoreCase);

        var setCookie = Phase0TestHelpers.FindRefreshSetCookie(response);
        Assert.NotNull(setCookie);
        var attributes = setCookie.ToLowerInvariant();
        Assert.Contains("httponly", attributes);
        Assert.Contains("secure", attributes);
        Assert.Contains("samesite=strict", attributes);
        Assert.Contains("path=/api/auth", attributes);
    }

    [Fact]
    public async Task Refresh_WithoutCookie_IsUnauthorized()
    {
        var response = await _fixture.CreateClient().PostAsync("/api/auth/refresh", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesTheCookieTokenAndClearsTheCookie()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(), _fixture.Data.OwnerAEmail, _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add("Cookie", $"{AlcanceOne.Web.Auth.RefreshTokenCookie.Name}={login.RefreshToken}");
        var logout = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(string.Empty, Phase0TestHelpers.ReadRefreshCookie(logout));

        var refresh = await Phase0TestHelpers.RefreshAsync(_fixture.CreateClient(), login.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
    }

    [Fact]
    public async Task Api_SerializesEnumsAsNames()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(), _fixture.Data.VendorEmail, _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var json = await client.GetStringAsync("/api/auth/me");

        Assert.Contains("\"scope\":\"Vendor\"", json);
    }

    [Fact]
    public async Task SuspendedTenant_UserCannotLogInOrRefresh()
    {
        var (tenantId, ownerEmail) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        var client = _fixture.CreateClient();
        var login = await Phase0TestHelpers.LoginAsync(client, ownerEmail, _fixture.Data.Password);

        await _fixture.UpdateTenantAsync(tenantId, tenant => tenant.SetStatus(TenantStatus.Suspended));

        var refresh = await Phase0TestHelpers.RefreshAsync(client, login.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var relogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(ownerEmail, _fixture.Data.Password));
        Assert.Equal(HttpStatusCode.Unauthorized, relogin.StatusCode);
    }

    [Fact]
    public async Task Login_IsRateLimitedPerClient()
    {
        var client = _fixture.CreateClientWithAuthRateLimit(permitLimit: 3);
        var request = new LoginRequest("nobody@rate-limit.test", "WrongPassword123!");

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var allowed = await client.PostAsJsonAsync("/api/auth/login", request);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var throttled = await client.PostAsJsonAsync("/api/auth/login", request);
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    [Fact]
    public async Task Login_AuditsFailedAttemptsForKnownUsers()
    {
        var email = await _fixture.CreateTenantAUserAsync("audit-failure");
        var client = _fixture.CreateClient();

        var failed = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(email, "WrongPassword123!"));
        Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await _fixture.FindUserByEmailAsync(email);

        var actions = await dbContext.AuditLogs
            .IgnoreQueryFilters()
            .Where(log => log.ActorUserId == user.Id)
            .Select(log => log.Action)
            .ToListAsync();

        Assert.Contains("auth.login_failed", actions);
    }

    [Fact]
    public async Task Refresh_ConcurrentUseOfSameTokenIssuesAtMostOneNewToken()
    {
        var client = _fixture.CreateClient();
        var login = await Phase0TestHelpers.LoginAsync(
            client,
            _fixture.Data.OwnerAEmail,
            _fixture.Data.Password);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            Phase0TestHelpers.RefreshAsync(_fixture.CreateClient(), login.RefreshToken)));

        var succeeded = responses.Where(response => response.StatusCode == HttpStatusCode.OK).ToList();
        Assert.Single(succeeded);

        // The losing requests count as reuse, so the whole token family is revoked,
        // including the one token that was issued.
        var issuedToken = Phase0TestHelpers.ReadRefreshCookie(succeeded[0]);
        Assert.False(string.IsNullOrWhiteSpace(issuedToken));

        var followUp = await Phase0TestHelpers.RefreshAsync(client, issuedToken!);
        Assert.Equal(HttpStatusCode.Unauthorized, followUp.StatusCode);
    }
}
