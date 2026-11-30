using AlcanceOne.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlcanceOne.Infrastructure.Persistence;

public sealed class DatabaseInitializer
{
    private readonly IServiceProvider _services;
    private readonly IConfiguration _configuration;

    public DatabaseInitializer(
        IServiceProvider services,
        IConfiguration configuration)
    {
        _services = services;
        _configuration = configuration;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _services.CreateScope();

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (_configuration.GetValue<bool>("Database:AutoMigrate", true))
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        await scope.ServiceProvider.GetRequiredService<PermissionSeeder>().SeedAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(cancellationToken);
    }
}
