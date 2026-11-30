using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlcanceOne.Api.IntegrationTests;

/// <summary>
/// Users and roles are filtered like other tenant-owned data: a tenant request sees only
/// its own tenant's users and roles, a vendor request only vendor ones, and anything
/// else (no scope, storefront) sees none.
/// </summary>
[Collection(Phase0Collection.Name)]
public sealed class IdentityIsolationTests
{
    private readonly Phase0Fixture _fixture;

    public IdentityIsolationTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task TenantContext_SeesOnlyItsOwnTenantsUsersAndRoles()
    {
        using var scope = CreateScope(TenantResolutionResult.ForTenant(_fixture.Data.TenantAId, Guid.NewGuid()));
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var users = await dbContext.Users.Select(user => new { user.Scope, user.TenantId }).ToListAsync();
        var roles = await dbContext.Roles.Select(role => new { role.Scope, role.TenantId }).ToListAsync();

        Assert.NotEmpty(users);
        Assert.All(users, user => Assert.Equal((UserScope.Tenant, (Guid?)_fixture.Data.TenantAId), (user.Scope, user.TenantId)));
        Assert.NotEmpty(roles);
        Assert.All(roles, role => Assert.Equal((UserScope.Tenant, (Guid?)_fixture.Data.TenantAId), (role.Scope, role.TenantId)));
    }

    [Fact]
    public async Task VendorContext_SeesOnlyVendorUsersAndRoles()
    {
        using var scope = CreateScope(TenantResolutionResult.ForVendor(Guid.NewGuid()));
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var users = await dbContext.Users.Select(user => new { user.Scope, user.TenantId }).ToListAsync();
        var roles = await dbContext.Roles.Select(role => new { role.Scope, role.TenantId }).ToListAsync();

        Assert.NotEmpty(users);
        Assert.All(users, user => Assert.Equal((UserScope.Vendor, (Guid?)null), (user.Scope, user.TenantId)));
        Assert.NotEmpty(roles);
        Assert.All(roles, role => Assert.Equal((UserScope.Vendor, (Guid?)null), (role.Scope, role.TenantId)));
    }

    public static TheoryData<string> NonStaffContexts => ["none", "storefront"];

    [Theory]
    [MemberData(nameof(NonStaffContexts))]
    public async Task NonStaffContexts_SeeNoUsersOrRoles(string context)
    {
        using var scope = CreateScope(context == "storefront"
            ? TenantResolutionResult.ForStorefront(_fixture.Data.TenantAId)
            : TenantResolutionResult.None);
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await dbContext.Users.ToListAsync());
        Assert.Empty(await dbContext.Roles.ToListAsync());
    }

    private IServiceScope CreateScope(TenantResolutionResult context)
    {
        var scope = _fixture.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().Apply(context);
        return scope;
    }
}
