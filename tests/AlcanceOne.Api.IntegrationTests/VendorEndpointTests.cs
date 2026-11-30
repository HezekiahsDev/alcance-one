using System.Net;
using System.Net.Http.Json;
using AlcanceOne.Application.Auth;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Api.IntegrationTests;

[Collection(Phase0Collection.Name)]
public sealed class VendorEndpointTests
{
    private readonly Phase0Fixture _fixture;

    public VendorEndpointTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Vendor_CanListAllTenantsThroughExplicitVendorEndpoint()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.VendorEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var tenants = await client.GetFromJsonAsync<List<TenantSummary>>("/api/vendor/tenants");

        Assert.NotNull(tenants);
        Assert.Contains(tenants, tenant => tenant.Id == _fixture.Data.TenantAId);
        Assert.Contains(tenants, tenant => tenant.Id == _fixture.Data.TenantBId);
        Assert.Equal(
            TenantStatus.Active.ToString(),
            tenants.Single(tenant => tenant.Id == _fixture.Data.TenantAId).Status);
    }

    [Fact]
    public async Task TenantOwner_IsDeniedVendorEndpoint()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.OwnerAEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var response = await client.GetAsync("/api/vendor/tenants");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Vendor_IsDeniedWithMissingPlatformPermission()
    {
        var email = await _fixture.CreateVendorUserWithoutRolesAsync();
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            email,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var response = await client.GetAsync("/api/vendor/tenants");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Vendor_TenantListExcludesSoftDeletedTenants()
    {
        var (deletedTenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        await _fixture.UpdateTenantAsync(deletedTenantId, tenant => tenant.SoftDelete());

        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.VendorEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var tenants = await client.GetFromJsonAsync<List<TenantSummary>>("/api/vendor/tenants");

        Assert.NotNull(tenants);
        Assert.Contains(tenants, tenant => tenant.Id == _fixture.Data.TenantAId);
        Assert.DoesNotContain(tenants, tenant => tenant.Id == deletedTenantId);
    }
}
