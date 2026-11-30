using System.Collections.Generic;
using AlcanceOne.Application.Auth;
using AlcanceOne.Application.Authorization;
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

        _factory = new TestAppFactory();
        var services = _factory.Services;
        Data = await SeedTestDataAsync(services);
    }

    public HttpClient CreateClient() =>
        (_factory ?? throw new InvalidOperationException("Fixture is not initialized.")).CreateClient();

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
        return factory.CreateClient();
    }

    /// <summary>
    /// Creates an extra active tenant-A user for tests that mutate user state
    /// (for example lockout), so shared fixture users stay usable.
    /// </summary>
    public async Task<string> CreateTenantAUserAsync(string emailPrefix)
    {
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"{emailPrefix}-{Guid.NewGuid():N}@tenant-a.test";

        await CreateUserAsync(userManager, email, UserScope.Tenant, Data.TenantAId, "tenant-a.cashier");

        return email;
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

    private static async Task<Phase0TestData> SeedTestDataAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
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

        var vendorRole = await roleManager.FindByNameAsync("PlatformSuperAdmin")
            ?? throw new InvalidOperationException("Vendor role was not seeded.");

        var ownerEmail = "owner@tenant-a.test";
        var cashierEmail = "cashier@tenant-a.test";
        var vendorEmail = "admin@platform.test";

        await CreateUserAsync(
            userManager,
            ownerEmail,
            UserScope.Tenant,
            tenantA.Id,
            rolesA["TenantOwner"].Name!);

        await CreateUserAsync(
            userManager,
            cashierEmail,
            UserScope.Tenant,
            tenantA.Id,
            rolesA["Cashier"].Name!);

        await CreateUserAsync(
            userManager,
            vendorEmail,
            UserScope.Vendor,
            null,
            vendorRole.Name!);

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

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        UserScope scope,
        Guid? tenantId,
        string roleName)
    {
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
