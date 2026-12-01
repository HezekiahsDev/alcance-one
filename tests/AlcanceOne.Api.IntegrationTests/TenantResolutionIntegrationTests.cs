using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using Microsoft.Extensions.DependencyInjection;

namespace AlcanceOne.Api.IntegrationTests;

[Collection(Phase0Collection.Name)]
public sealed class TenantResolutionIntegrationTests
{
    private readonly Phase0Fixture _fixture;

    public TenantResolutionIntegrationTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ApiClaims_ResolveToTenantScope()
    {
        using var scope = _fixture.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ITenantResolver>();

        var result = await resolver.ResolveAsync(new TenantResolutionRequest(
            User: TestPrincipals.TenantA(_fixture.Data.TenantAId),
            Host: "localhost",
            Path: "/api/tenant/stores",
            IsApiRequest: true));

        Assert.Equal(UserScope.Tenant, result.Scope);
        Assert.Equal(_fixture.Data.TenantAId, result.TenantId);
    }

    [Fact]
    public async Task StorefrontPath_ResolvesKnownTenant()
    {
        using var scope = _fixture.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ITenantResolver>();

        var result = await resolver.ResolveAsync(new TenantResolutionRequest(
            User: null,
            Host: "localhost",
            Path: "/s/tenant-a",
            IsApiRequest: false));

        Assert.Equal(UserScope.Storefront, result.Scope);
        Assert.Equal(_fixture.Data.TenantAId, result.TenantId);
    }

    [Fact]
    public async Task StorefrontSlug_ResolvesKnownTenant()
    {
        using var scope = _fixture.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ITenantResolver>();

        var result = await resolver.ResolveAsync(new TenantResolutionRequest(
            User: null,
            Host: "tenant-a.example.test",
            Path: "/",
            IsApiRequest: false));

        Assert.Equal(UserScope.Storefront, result.Scope);
        Assert.Equal(_fixture.Data.TenantAId, result.TenantId);
    }

    [Theory]
    [InlineData("missing-tenant.example.test", "/")]
    [InlineData("localhost", "/s/does-not-exist")]
    public async Task UnknownStorefront_DoesNotResolveTenant(string host, string path)
    {
        using var scope = _fixture.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ITenantResolver>();

        var result = await resolver.ResolveAsync(new TenantResolutionRequest(
            User: null,
            Host: host,
            Path: path,
            IsApiRequest: false));

        Assert.Equal(UserScope.None, result.Scope);
        Assert.Null(result.TenantId);
    }
}
