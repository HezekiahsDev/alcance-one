using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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

    [Theory]
    [InlineData("tenant-a.cashier")]
    [InlineData("tenant-a.store-manager")]
    public async Task NonOwnerStaff_CanReadOnlyOwnTenantStores(string roleName)
    {
        var email = await _fixture.CreateTenantAUserAsync("store-reader", roleName);
        var login = await Phase0TestHelpers.LoginAsync(
            _fixture.CreateClient(),
            email,
            _fixture.Data.Password);
        var client = Phase0TestHelpers.CreateAuthenticatedClient(_fixture, login);

        var stores = await client.GetFromJsonAsync<List<StoreSummary>>("/api/tenant/stores");

        Assert.NotNull(stores);
        var store = Assert.Single(stores);
        Assert.Equal(_fixture.Data.StoreAId, store.Id);
    }

    // Phase 0 exit criterion: a cashier is denied manager/admin operations. No endpoint
    // uses these policies yet, so evaluate the policies directly as the request would.
    [Theory]
    [InlineData(AuthorizationPolicies.CanManageUsers)]
    [InlineData(AuthorizationPolicies.CanManageTenantSettings)]
    public async Task ManagerPolicies_DenyCashierAndAllowOwner(string policy)
    {
        Assert.False(await AuthorizeTenantAUserAsync(_fixture.Data.CashierAEmail, policy));
        Assert.True(await AuthorizeTenantAUserAsync(_fixture.Data.OwnerAEmail, policy));
    }

    private async Task<bool> AuthorizeTenantAUserAsync(string email, string policy)
    {
        using var scope = _fixture.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);

        scope.ServiceProvider.GetRequiredService<ITenantContext>()
            .Apply(TenantResolutionResult.ForTenant(_fixture.Data.TenantAId, user.Id));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())],
            authenticationType: "Test"));

        var result = await scope.ServiceProvider
            .GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(principal, policy);

        return result.Succeeded;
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
