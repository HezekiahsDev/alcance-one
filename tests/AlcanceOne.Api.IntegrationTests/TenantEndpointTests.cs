using System.Net;
using System.Net.Http.Json;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlcanceOne.Api.IntegrationTests;

[Collection(Phase0Collection.Name)]
public sealed class TenantEndpointTests
{
    private readonly Phase0Fixture _fixture;

    public TenantEndpointTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task TenantOwner_CanReadOnlyOwnTenantStores()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.OwnerAEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var stores = await client.GetFromJsonAsync<List<StoreSummary>>("/api/tenant/stores");

        Assert.NotNull(stores);
        var store = Assert.Single(stores);
        Assert.Equal(_fixture.Data.StoreAId, store.Id);
        Assert.Equal(_fixture.Data.TenantAId, store.TenantId);
        Assert.DoesNotContain(stores, item => item.Id == _fixture.Data.StoreBId);
    }

    [Fact]
    public async Task Cashier_IsDeniedTenantSettingsAccess()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.CashierAEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var response = await client.GetAsync("/api/tenant/stores");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Vendor_IsDeniedTenantDataEndpoint()
    {
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            _fixture.Data.VendorEmail,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var response = await client.GetAsync("/api/tenant/stores");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task VendorContext_ReturnsNoStoresThroughTenantQueryFilter()
    {
        using var scope = _fixture.Services.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Apply(TenantResolutionResult.ForVendor(Guid.NewGuid()));

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await dbContext.Stores.ToListAsync());
    }
}
