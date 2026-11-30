using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Audit;
using AlcanceOne.Domain.Common;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlcanceOne.Api.IntegrationTests;

[Collection(Phase0Collection.Name)]
public sealed class FoundationTests
{
    private readonly Phase0Fixture _fixture;

    public FoundationTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task InitialMigration_IsApplied()
    {
        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var applied = await dbContext.Database.GetAppliedMigrationsAsync();

        Assert.Contains(applied, migration => migration.EndsWith("_InitialFoundation"));
    }

    [Fact]
    public async Task Seed_CreatesAllFoundationPermissions()
    {
        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var keys = await dbContext.Permissions
            .Select(permission => permission.Key)
            .ToListAsync();

        foreach (var key in PermissionConstants.TenantPermissions)
        {
            Assert.Contains(key, keys);
        }

        foreach (var key in PermissionConstants.VendorPermissions)
        {
            Assert.Contains(key, keys);
        }
    }

    [Fact]
    public async Task Seed_CreatesExpectedTenantAndVendorRoles()
    {
        using var scope = _fixture.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        var roleNames = await roleManager.Roles
            .Select(role => role.Name)
            .ToListAsync();

        Assert.Contains("PlatformSuperAdmin", roleNames);
        Assert.Contains("tenant-a.tenant-owner", roleNames);
        Assert.Contains("tenant-a.store-manager", roleNames);
        Assert.Contains("tenant-a.cashier", roleNames);
        Assert.Contains("tenant-b.tenant-owner", roleNames);
    }

    [Fact]
    public async Task VendorContext_DoesNotReadTenantRowsThroughTenantDbSets()
    {
        using var scope = _fixture.Services.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Apply(TenantResolutionResult.ForVendor(Guid.NewGuid()));

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await dbContext.Tenants.ToListAsync());
        Assert.Empty(await dbContext.Stores.ToListAsync());
    }

    [Fact]
    public async Task TenantContext_ReadsOnlyItsOwnTenantRows()
    {
        using var scope = _fixture.Services.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Apply(TenantResolutionResult.ForTenant(_fixture.Data.TenantAId, Guid.NewGuid()));

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var tenantIds = await dbContext.Tenants
            .Select(tenant => tenant.Id)
            .ToListAsync();
        var storeIds = await dbContext.Stores
            .Select(store => store.Id)
            .ToListAsync();

        Assert.Equal([_fixture.Data.TenantAId], tenantIds);
        Assert.Equal([_fixture.Data.StoreAId], storeIds);
    }

    [Fact]
    public async Task StorefrontContext_DoesNotReadStaffOnlyTenantRows()
    {
        // Make sure tenant A has an audit row, so an empty result means "filtered", not "no data".
        using (var seedScope = _fixture.Services.CreateScope())
        {
            var seedContext = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            seedContext.AuditLogs.Add(AuditLog.Create(UserScope.Tenant, _fixture.Data.TenantAId, null, "test.storefront_probe"));
            await seedContext.SaveChangesAsync();
        }

        using var scope = _fixture.Services.CreateScope();
        var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        tenantContext.Apply(TenantResolutionResult.ForStorefront(_fixture.Data.TenantAId));

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Empty(await dbContext.AuditLogs.ToListAsync());
        Assert.Empty(await dbContext.RolePermissions.ToListAsync());
        Assert.Empty(await dbContext.RefreshTokens.ToListAsync());
        Assert.Empty(await dbContext.Stores.ToListAsync());
        Assert.Empty(await dbContext.Tenants.ToListAsync());
    }

    [Fact]
    public async Task PermissionService_ResolvesUserPermissionsRegardlessOfRequestScope()
    {
        // A fresh user, so nothing is cached for them yet. The request scope is None,
        // as it is for a suspended-tenant request; the result must not depend on it.
        var email = await _fixture.CreateTenantAUserAsync("perm-scope");

        using var scope = _fixture.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var permissionService = scope.ServiceProvider.GetRequiredService<IPermissionService>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);

        var permissions = await permissionService.GetPermissionsAsync(user.Id);

        Assert.Contains(PermissionConstants.OrdersRead, permissions);
        Assert.DoesNotContain(PermissionConstants.UsersManage, permissions);
    }

    [Fact]
    public async Task StartupSeed_RestoresMissingBasePermissionsForExistingTenants()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        var ownerRoleId = await GetTenantRoleIdAsync(tenantId, "TenantOwner");

        // Simulate a role created before a permission was added to its base definition.
        using (var scope = _fixture.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var removed = await dbContext.RolePermissions
                .IgnoreQueryFilters()
                .Where(mapping => mapping.RoleId == ownerRoleId &&
                                  dbContext.Permissions.Any(permission =>
                                      permission.Id == mapping.PermissionId &&
                                      permission.Key == PermissionConstants.OrdersRead))
                .ExecuteDeleteAsync();
            Assert.Equal(1, removed);
        }

        await RunStartupSeedAsync();

        Assert.Contains(PermissionConstants.OrdersRead, await GetRolePermissionKeysAsync(ownerRoleId));
    }

    [Fact]
    public async Task StartupSeed_DoesNotDuplicateBaseRolesAfterSlugChange()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        await _fixture.UpdateTenantAsync(tenantId, tenant => tenant.ChangeSlug($"renamed-{Guid.NewGuid():N}"[..20]));

        await RunStartupSeedAsync();

        using var scope = _fixture.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var roleCount = await roleManager.Roles.CountAsync(role => role.TenantId == tenantId);

        Assert.Equal(3, roleCount);
    }

    [Fact]
    public async Task StartupSeed_AdoptsBaseRolesCreatedBeforeSystemRoleKey()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();

        using (var scope = _fixture.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cleared = await dbContext.Roles
                .Where(role => role.TenantId == tenantId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(role => role.SystemRoleKey, (string?)null));
            Assert.Equal(3, cleared);
        }

        await RunStartupSeedAsync();

        using var verifyScope = _fixture.Services.CreateScope();
        var roleManager = verifyScope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var keys = await roleManager.Roles
            .Where(role => role.TenantId == tenantId)
            .Select(role => role.SystemRoleKey)
            .OrderBy(key => key)
            .ToListAsync();

        Assert.Equal(["Cashier", "StoreManager", "TenantOwner"], keys);
    }

    private async Task RunStartupSeedAsync()
    {
        using var scope = _fixture.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
    }

    private async Task<Guid> GetTenantRoleIdAsync(Guid tenantId, string displayName)
    {
        using var scope = _fixture.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        return await roleManager.Roles
            .Where(role => role.TenantId == tenantId && role.DisplayName == displayName)
            .Select(role => role.Id)
            .SingleAsync();
    }

    private async Task<List<string>> GetRolePermissionKeysAsync(Guid roleId)
    {
        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await dbContext.RolePermissions
            .IgnoreQueryFilters()
            .Where(mapping => mapping.RoleId == roleId)
            .Join(dbContext.Permissions, mapping => mapping.PermissionId, permission => permission.Id,
                (_, permission) => permission.Key)
            .ToListAsync();
    }
}
