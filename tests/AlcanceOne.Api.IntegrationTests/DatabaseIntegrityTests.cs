using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;
using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace AlcanceOne.Api.IntegrationTests;

/// <summary>
/// Rules the database itself must enforce, independent of application code:
/// foreign keys, scope/tenant check constraints, and unique emails.
/// </summary>
[Collection(Phase0Collection.Name)]
public sealed class DatabaseIntegrityTests
{
    private readonly Phase0Fixture _fixture;

    public DatabaseIntegrityTests(Phase0Fixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData(UserScope.Vendor, true)]   // vendor user must not carry a tenant
    [InlineData(UserScope.Tenant, false)]  // tenant user must carry a tenant
    [InlineData(UserScope.Storefront, true)] // never a user scope
    public async Task Users_RejectScopeTenantMismatch(UserScope scope, bool withTenant)
    {
        using var scope_ = _fixture.Services.CreateScope();
        var dbContext = scope_.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = $"bad-scope-{Guid.NewGuid():N}@integrity.test";

        dbContext.Users.Add(new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            Scope = scope,
            TenantId = withTenant ? _fixture.Data.TenantAId : null,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await AssertPostgresErrorAsync(PostgresErrorCodes.CheckViolation, () => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Roles_RejectTenantRoleWithoutTenant()
    {
        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var name = $"bad-role-{Guid.NewGuid():N}";

        dbContext.Roles.Add(new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            DisplayName = name,
            Scope = UserScope.Tenant,
            TenantId = null
        });

        await AssertPostgresErrorAsync(PostgresErrorCodes.CheckViolation, () => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task RolePermissions_RejectTenantMappingWithoutTenant()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        var roleId = await GetBaseRoleIdAsync(tenantId, "Cashier");
        var permissionId = await CreateTestPermissionAsync();

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // The domain factory refuses this combination, so insert it directly.
        await AssertPostgresErrorAsync(PostgresErrorCodes.CheckViolation, () =>
            dbContext.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO "RolePermissions" ("Id", "RoleId", "PermissionId", "Scope", "TenantId")
                VALUES ({Guid.NewGuid()}, {roleId}, {permissionId}, 1, NULL)
                """));
    }

    [Fact]
    public async Task Users_RejectDuplicateEmailAcrossTenants()
    {
        var (_, existingEmail) = await _fixture.CreateIsolatedTenantWithOwnerAsync();

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userName = $"dup-{Guid.NewGuid():N}";

        // Bypass UserManager's validator: the database must refuse it on its own.
        dbContext.Users.Add(new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = existingEmail,
            NormalizedEmail = existingEmail.ToUpperInvariant(),
            Scope = UserScope.Tenant,
            TenantId = _fixture.Data.TenantAId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await AssertPostgresErrorAsync(PostgresErrorCodes.UniqueViolation, () => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task DeletingUser_DeletesTheirRefreshTokens()
    {
        var email = await _fixture.CreateTenantAUserAsync("token-cascade");
        await Phase0TestHelpers.LoginAsync(_fixture.CreateClient(), email, _fixture.Data.Password);

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        Assert.NotNull(user);

        Assert.True(await dbContext.RefreshTokens.IgnoreQueryFilters().AnyAsync(token => token.UserId == user.Id));

        Assert.True((await userManager.DeleteAsync(user)).Succeeded);

        Assert.False(await dbContext.RefreshTokens.IgnoreQueryFilters().AnyAsync(token => token.UserId == user.Id));
    }

    [Fact]
    public async Task DeletingRole_DeletesItsPermissionMappings()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        var roleId = await GetBaseRoleIdAsync(tenantId, "Cashier");

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        Assert.True(await dbContext.RolePermissions.IgnoreQueryFilters().AnyAsync(mapping => mapping.RoleId == roleId));

        var role = await roleManager.FindByIdAsync(roleId.ToString());
        Assert.NotNull(role);
        Assert.True((await roleManager.DeleteAsync(role)).Succeeded);

        Assert.False(await dbContext.RolePermissions.IgnoreQueryFilters().AnyAsync(mapping => mapping.RoleId == roleId));
    }

    [Fact]
    public async Task HardDeletingTenantWithDependents_IsRefused()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.Stores.Add(Store.Create(tenantId, "Integrity Store", "main", "USD", "UTC"));
        await dbContext.SaveChangesAsync();

        await AssertPostgresErrorAsync(PostgresErrorCodes.ForeignKeyViolation, () =>
            dbContext.Tenants.IgnoreQueryFilters().Where(tenant => tenant.Id == tenantId).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task DeletingPermissionInUse_IsRefused()
    {
        var (tenantId, _) = await _fixture.CreateIsolatedTenantWithOwnerAsync();
        var roleId = await GetBaseRoleIdAsync(tenantId, "Cashier");
        var permissionId = await CreateTestPermissionAsync();

        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        dbContext.RolePermissions.Add(RolePermission.Create(roleId, permissionId, PermissionScope.Tenant, tenantId));
        await dbContext.SaveChangesAsync();

        await AssertPostgresErrorAsync(PostgresErrorCodes.ForeignKeyViolation, () =>
            dbContext.Permissions.Where(permission => permission.Id == permissionId).ExecuteDeleteAsync());
    }

    private async Task<Guid> GetBaseRoleIdAsync(Guid tenantId, string systemRoleKey)
    {
        using var scope = _fixture.Services.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        return await roleManager.Roles
            .Where(role => role.TenantId == tenantId && role.SystemRoleKey == systemRoleKey)
            .Select(role => role.Id)
            .SingleAsync();
    }

    private async Task<Guid> CreateTestPermissionAsync()
    {
        using var scope = _fixture.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var permission = Permission.Create($"test.integrity-{Guid.NewGuid():N}", PermissionScope.Tenant);

        dbContext.Permissions.Add(permission);
        await dbContext.SaveChangesAsync();

        return permission.Id;
    }

    private static async Task AssertPostgresErrorAsync(string sqlState, Func<Task> action)
    {
        var exception = await Assert.ThrowsAnyAsync<Exception>(action);
        var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;

        Assert.True(postgres is not null, $"Expected PostgreSQL error {sqlState}, got: {exception}");
        Assert.Equal(sqlState, postgres.SqlState);
    }
}
