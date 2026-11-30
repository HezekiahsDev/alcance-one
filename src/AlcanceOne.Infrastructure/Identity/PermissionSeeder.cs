using AlcanceOne.Application.Authorization;
using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class PermissionSeeder
{
    private readonly AppDbContext _dbContext;

    public PermissionSeeder(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingKeys = await _dbContext.Permissions
            .Select(permission => permission.Key)
            .ToListAsync(cancellationToken);

        foreach (var key in PermissionConstants.TenantPermissions)
        {
            AddIfMissing(key, PermissionScope.Tenant, existingKeys);
        }

        foreach (var key in PermissionConstants.VendorPermissions)
        {
            AddIfMissing(key, PermissionScope.Vendor, existingKeys);
        }

        if (_dbContext.ChangeTracker.HasChanges())
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private void AddIfMissing(
        string key,
        PermissionScope scope,
        ICollection<string> existingKeys)
    {
        if (existingKeys.Contains(key))
        {
            return;
        }

        _dbContext.Permissions.Add(Permission.Create(key, scope));
        existingKeys.Add(key);
    }
}
