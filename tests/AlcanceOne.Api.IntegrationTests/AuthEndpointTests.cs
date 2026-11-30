using System.Net;
using System.Net.Http.Json;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Domain.Common;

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

        var firstRefresh = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(login.Tokens.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);

        var rotated = await firstRefresh.Content.ReadFromJsonAsync<TokenPair>();
        Assert.NotNull(rotated);
        Assert.NotEqual(login.Tokens.RefreshToken, rotated.RefreshToken);

        var reused = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(login.Tokens.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reused.StatusCode);

        var revokedFamily = await client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, revokedFamily.StatusCode);
    }
}
