using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Audit;
using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;
using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace AlcanceOne.Infrastructure.Persistence;

public sealed class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Store> Stores => Set<Store>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Every filter below matches only UserScope.Tenant or UserScope.Vendor.
        // UserScope.Storefront (anonymous visitors) and UserScope.None see no rows;
        // storefront features must opt in explicitly per entity when they are built.
        builder.Entity<Tenant>().HasQueryFilter(tenant =>
            !tenant.IsDeleted &&
            _tenantContext.Scope == UserScope.Tenant &&
            tenant.Id == _tenantContext.TenantId);

        builder.Entity<Store>().HasQueryFilter(store =>
            !store.IsDeleted &&
            _tenantContext.Scope == UserScope.Tenant &&
            store.TenantId == _tenantContext.TenantId);

        // Users and roles: own tenant only for tenant requests, vendor-only for vendor
        // requests. Code that needs a user before any tenant is known (sign-in, refresh,
        // permission resolution) goes through IdentityLookup instead.
        builder.Entity<ApplicationUser>().HasQueryFilter(user =>
            (_tenantContext.Scope == UserScope.Tenant &&
             user.Scope == UserScope.Tenant &&
             user.TenantId == _tenantContext.TenantId) ||
            (_tenantContext.Scope == UserScope.Vendor &&
             user.Scope == UserScope.Vendor));

        builder.Entity<ApplicationRole>().HasQueryFilter(role =>
            (_tenantContext.Scope == UserScope.Tenant &&
             role.Scope == UserScope.Tenant &&
             role.TenantId == _tenantContext.TenantId) ||
            (_tenantContext.Scope == UserScope.Vendor &&
             role.Scope == UserScope.Vendor));

        builder.Entity<RolePermission>().HasQueryFilter(mapping =>
            (_tenantContext.Scope == UserScope.Vendor &&
             mapping.Scope == PermissionScope.Vendor) ||
            (_tenantContext.Scope == UserScope.Tenant &&
             mapping.Scope == PermissionScope.Tenant &&
             mapping.TenantId == _tenantContext.TenantId));

        builder.Entity<AuditLog>().HasQueryFilter(log =>
            (_tenantContext.Scope == UserScope.Vendor && log.Scope == UserScope.Vendor) ||
            (_tenantContext.Scope == UserScope.Tenant &&
             log.Scope == UserScope.Tenant &&
             log.TenantId == _tenantContext.TenantId));

        builder.Entity<RefreshToken>().HasQueryFilter(token =>
            (_tenantContext.Scope == UserScope.Tenant || _tenantContext.Scope == UserScope.Vendor) &&
            token.UserId == _tenantContext.UserId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyTimestamps()
    {
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
            }
        }
    }
}
