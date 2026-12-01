using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.MultiTenancy;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.Extensions.Options;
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

    [Theory]
    [InlineData("TENANT-A.Example.Test")]
    [InlineData("tenant-a.example.test.")]
    public async Task StorefrontSlug_ToleratesCaseAndTrailingDot(string host)
    {
        var result = await ResolveStorefrontHostAsync(host);

        Assert.Equal(UserScope.Storefront, result.Scope);
        Assert.Equal(_fixture.Data.TenantAId, result.TenantId);
    }

    // Slug "tenant-a" exists, so each of these would resolve if the host were matched loosely.
    [Theory]
    [InlineData("example.test")]                    // bare root domain
    [InlineData("a.tenant-a.example.test")]         // nested subdomain
    [InlineData("tenant-a.example.test.evil.com")]  // root is not the suffix
    [InlineData("tenant-a.evil-example.test")]      // lookalike root
    [InlineData("tenant-a.other.test")]             // unconfigured root
    [InlineData("www.example.test")]                // reserved label
    public async Task StorefrontHost_OutsideConfiguredRootDoesNotResolve(string host)
    {
        var result = await ResolveStorefrontHostAsync(host);

        Assert.Equal(UserScope.None, result.Scope);
        Assert.Null(result.TenantId);
    }

    [Fact]
    public async Task NoRootDomains_HostNeverResolvesButPathStillDoes()
    {
        // Production default (appsettings.json): no roots configured.
        Assert.Null((await ResolveWithRootsAsync("tenant-a.example.test", "/", [])).TenantId);
        Assert.Equal(
            _fixture.Data.TenantAId,
            (await ResolveWithRootsAsync("anything.test", "/s/tenant-a", [])).TenantId);
    }

    [Fact]
    public async Task OverlappingRootDomains_MatchTheLongestRoot()
    {
        var result = await ResolveWithRootsAsync(
            "tenant-a.shop.example.test",
            "/",
            ["example.test", "shop.example.test"]);

        Assert.Equal(_fixture.Data.TenantAId, result.TenantId);
    }

    private async Task<TenantResolutionResult> ResolveWithRootsAsync(
        string host,
        string path,
        List<string> rootDomains)
    {
        using var scope = _fixture.Services.CreateScope();
        var resolver = new TenantResolver(
            scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            Options.Create(new StorefrontOptions { RootDomains = rootDomains }));

        return await resolver.ResolveAsync(new TenantResolutionRequest(
            User: null,
            Host: host,
            Path: path,
            IsApiRequest: false));
    }

    private async Task<TenantResolutionResult> ResolveStorefrontHostAsync(string host)
    {
        using var scope = _fixture.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<ITenantResolver>();

        return await resolver.ResolveAsync(new TenantResolutionRequest(
            User: null,
            Host: host,
            Path: "/",
            IsApiRequest: false));
    }
}
