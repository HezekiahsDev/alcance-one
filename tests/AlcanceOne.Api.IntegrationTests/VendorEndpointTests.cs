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
        Assert.All(tenants, tenant => Assert.Equal(TenantStatus.Active.ToString(), tenant.Status));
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
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.VendorEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var response = await client.GetAsync("/api/tenant/stores");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
