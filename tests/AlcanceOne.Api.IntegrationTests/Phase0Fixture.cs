using System.Collections.Generic;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using AlcanceOne.Web.RateLimiting;
using Npgsql;

namespace AlcanceOne.Api.IntegrationTests;

public sealed record Phase0TestData(
    Guid TenantAId,
    Guid TenantBId,
    Guid StoreAId,
    Guid StoreBId,
    string OwnerAEmail,
    string CashierAEmail,
    string VendorEmail,
    string Password);

public sealed class Phase0Fixture : IAsyncLifetime
{
    private const string TestPassword = "IntegrationTest123!";

    private readonly string _databaseName = $"alcance_one_tests_{Guid.NewGuid():N}";
    private string _adminConnectionString = string.Empty;
    private WebApplicationFactory<Program>? _factory;
    private readonly List<WebApplicationFactory<Program>> _derivedFactories = [];

    public string ConnectionString { get; private set; } = string.Empty;

    public Phase0TestData Data { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var host = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "localhost";
        var port = Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432";
        var user = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "alcance_one";
        var password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ?? "dev-password";

        var baseConnection = $"Host={host};Port={port};Username={user};Password={password}";
        _adminConnectionString = $"{baseConnection};Database=postgres";
        ConnectionString = $"{baseConnection};Database={_databaseName}";

        await using (var connection = new NpgsqlConnection(_adminConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                $"CREATE DATABASE \"{_databaseName}\"",
                connection);
            await command.ExecuteNonQueryAsync();
        }

        // WebApplicationFactory configures WebApplication.CreateBuilder, whose
        // Configuration is built before ConfigureWebHost runs, so in-memory
        // config added via ConfigureAppConfiguration does not reach Program.cs.
        // Environment variables are a configuration source read by CreateBuilder,
        // so they reliably override appsettings.json for the test host.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__Key", "integration-test-only-key-change-me-1234567890");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "AlcanceOne.Tests");
        Environment.SetEnvironmentVariable("Jwt__Audience", "AlcanceOne.Tests.Client");
        Environment.SetEnvironmentVariable("Database__AutoMigrate", "true");
        Environment.SetEnvironmentVariable("Seed__DemoData", "false");
        // Overrides the Development root ("localhost") so storefront host tests use example.test.
        Environment.SetEnvironmentVariable("Storefront__RootDomains__0", "example.test");

        _factory = new TestAppFactory();
        var services = _factory.Services;
        Data = await SeedTestDataAsync();
    }

    /// <summary>
    /// An HTTPS client (the refresh cookie is Secure) that does not keep cookies, so each
    /// test presents exactly the refresh token it means to.
    /// </summary>
    public HttpClient CreateClient() =>
        (_factory ?? throw new InvalidOperationException("Fixture is not initialized."))
            .CreateClient(ClientOptions);

    private static readonly WebApplicationFactoryClientOptions ClientOptions = new()
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false
    };

    public IServiceProvider Services =>
        (_factory ?? throw new InvalidOperationException("Fixture is not initialized.")).Services;

    /// <summary>
    /// Creates a client on a separate test host whose auth endpoints use the given
    /// rate limit. The shared host uses a very high limit so the suite's many logins
    /// are not throttled.
    /// </summary>
    public HttpClient CreateClientWithAuthRateLimit(int permitLimit)
    {
        var factory = (_factory ?? throw new InvalidOperationException("Fixture is not initialized."))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.Configure<AuthRateLimitOptions>(options =>
                {
                    options.PermitLimit = permitLimit;
                    options.WindowSeconds = 300;
                })));

        _derivedFactories.Add(factory);
        return factory.CreateClient(ClientOptions);
    }

    /// <summary>
    /// Creates an extra active tenant-A user for tests that mutate user state
    /// (for example lockout), so shared fixture users stay usable.
    /// </summary>
    public async Task<string> CreateTenantAUserAsync(string emailPrefix, string roleName = "tenant-a.cashier")
    {
        var email = $"{emailPrefix}-{Guid.NewGuid():N}@tenant-a.test";

        await CreateUserAsync(email, UserScope.Tenant, Data.TenantAId, roleName);

        return email;
    }

    /// <summary>
    /// A DI scope whose tenant context is already applied, as a request or system job
    /// would have it. Users and roles are query-filtered, so UserManager/RoleManager
    /// only see what that context may see.
    /// </summary>
    public IServiceScope CreateScopeAs(TenantResolutionResult context)
    {
        var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().Apply(context);
        return scope;
    }

    /// <summary>Looks a user up by email past the tenant filter (test setup only).</summary>
    public async Task<ApplicationUser> FindUserByEmailAsync(string email)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var normalizedEmail = email.ToUpperInvariant();

        return await dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(user => user.NormalizedEmail == normalizedEmail);
    }

    /// <summary>A tenant's seeded base role id, by its stable key (test setup only).</summary>
    public async Task<Guid> GetBaseRoleIdAsync(Guid tenantId, string systemRoleKey)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        return await dbContext.Roles
            .IgnoreQueryFilters()
            .Where(role => role.TenantId == tenantId && role.SystemRoleKey == systemRoleKey)
            .Select(role => role.Id)
            .SingleAsync();
    }

    public async Task DisposeAsync()
    {
        foreach (var factory in _derivedFactories)
        {
            factory.Dispose();
        }

        if (_factory is not null)
        {
            _factory.Dispose();
        }

        await using var connection = new NpgsqlConnection(_adminConnectionString);
        await connection.OpenAsync();

        await using var terminate = new NpgsqlCommand(
            "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @databaseName",
            connection);
        terminate.Parameters.AddWithValue("databaseName", _databaseName);
        await terminate.ExecuteNonQueryAsync();

        await using var drop = new NpgsqlCommand(
            $"DROP DATABASE IF EXISTS \"{_databaseName}\"",
            connection);
        await drop.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// Creates an isolated active tenant with one owner, for tests that change
    /// tenant state (suspend, delete) without touching the shared tenants A and B.
    /// </summary>
    public async Task<(Guid TenantId, string OwnerEmail)> CreateIsolatedTenantWithOwnerAsync()
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var identitySeeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

        var slug = $"iso-{Guid.NewGuid():N}"[..20];
        var tenant = Tenant.Create("Isolated Tenant", slug);
        dbContext.Tenants.Add(tenant);
        await dbContext.SaveChangesAsync();

        var roles = await identitySeeder.EnsureTenantRolesAsync(tenant.Id, slug);
        var email = $"owner@{slug}.test";
        await CreateUserAsync(email, UserScope.Tenant, tenant.Id, roles["TenantOwner"].Name!);

        return (tenant.Id, email);
    }

    /// <summary>Changes a tenant directly in the database, bypassing query filters.</summary>
    public async Task UpdateTenantAsync(Guid tenantId, Action<Tenant> change)
    {
        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var tenant = await dbContext.Tenants.IgnoreQueryFilters().SingleAsync(item => item.Id == tenantId);
        change(tenant);
        await dbContext.SaveChangesAsync();
    }

    /// <summary>Creates an active vendor-scope user with no roles, so no platform permissions.</summary>
    public async Task<string> CreateVendorUserWithoutRolesAsync()
    {
        var email = $"no-perms-{Guid.NewGuid():N}@platform.test";

        await CreateUserAsync(email, UserScope.Vendor, null, roleName: null);

        return email;
    }

    private async Task<Phase0TestData> SeedTestDataAsync()
    {
        using var scope = Services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var identitySeeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();

        var tenantA = Tenant.Create("Tenant A", "tenant-a");
        var tenantB = Tenant.Create("Tenant B", "tenant-b");

        dbContext.Tenants.AddRange(tenantA, tenantB);
        await dbContext.SaveChangesAsync();

        var storeA = Store.Create(tenantA.Id, "Tenant A Store", "main", "USD", "UTC");
        var storeB = Store.Create(tenantB.Id, "Tenant B Store", "main", "USD", "UTC");

        dbContext.Stores.AddRange(storeA, storeB);
        await dbContext.SaveChangesAsync();

        var rolesA = await identitySeeder.EnsureTenantRolesAsync(tenantA.Id, "tenant-a");
        var rolesB = await identitySeeder.EnsureTenantRolesAsync(tenantB.Id, "tenant-b");
        _ = rolesB;

        var ownerEmail = "owner@tenant-a.test";
        var cashierEmail = "cashier@tenant-a.test";
        var vendorEmail = "admin@platform.test";

        await CreateUserAsync(
            ownerEmail,
            UserScope.Tenant,
            tenantA.Id,
            rolesA["TenantOwner"].Name!);

        await CreateUserAsync(
            cashierEmail,
            UserScope.Tenant,
            tenantA.Id,
            rolesA["Cashier"].Name!);

        await CreateUserAsync(
            vendorEmail,
            UserScope.Vendor,
            null,
            "PlatformSuperAdmin");

        return new Phase0TestData(
            tenantA.Id,
            tenantB.Id,
            storeA.Id,
            storeB.Id,
            ownerEmail,
            cashierEmail,
            vendorEmail,
            TestPassword);
    }

    /// <summary>
    /// Creates a user inside their own tenant (or the vendor scope), the way system code
    /// does, so UserManager can find the role through the user/role query filters.
    /// </summary>
    private async Task CreateUserAsync(
        string email,
        UserScope scope,
        Guid? tenantId,
        string? roleName)
    {
        using var serviceScope = CreateScopeAs(TenantResolutionResult.ForSystem(scope, tenantId));
        var userManager = serviceScope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Scope = scope,
            TenantId = tenantId,
            FirstName = "Test",
            LastName = scope.ToString(),
            Status = AlcanceOne.Domain.Identity.UserStatus.Active,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        var result = await userManager.CreateAsync(user, TestPassword);

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not create test user {email}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }

        if (roleName is null)
        {
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(user, roleName);

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException($"Could not assign role {roleName} to {email}.");
        }
    }

    private sealed class TestAppFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services =>
                services.Configure<AuthRateLimitOptions>(options => options.PermitLimit = 10_000));
        }
    }
}
