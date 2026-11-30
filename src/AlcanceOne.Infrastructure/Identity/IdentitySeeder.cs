using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.Identity;
using AlcanceOne.Domain.MultiTenancy;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class IdentitySeeder
{
    private const string VendorRoleName = "PlatformSuperAdmin";
    private const string TenantOwnerKey = "TenantOwner";
    private const string StoreManagerKey = "StoreManager";
    private const string CashierKey = "Cashier";

    private readonly AppDbContext _dbContext;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantContext _tenantContext;
    private readonly IConfiguration _configuration;
    private readonly ILogger<IdentitySeeder> _logger;

    public IdentitySeeder(
        AppDbContext dbContext,
        RoleManager<ApplicationRole> roleManager,
        UserManager<ApplicationUser> userManager,
        ITenantContext tenantContext,
        IConfiguration configuration,
        ILogger<IdentitySeeder> logger)
    {
        _dbContext = dbContext;
        _roleManager = roleManager;
        _userManager = userManager;
        _tenantContext = tenantContext;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await EnsureVendorRoleAsync(cancellationToken);
        await SyncTenantBaseRolesAsync(cancellationToken);

        if (!_configuration.GetValue<bool>("Seed:DemoData"))
        {
            return;
        }

        await SeedDemoDataAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, ApplicationRole>> EnsureTenantRolesAsync(
        Guid tenantId,
        string? namePrefix = null,
        CancellationToken cancellationToken = default)
    {
        var prefix = string.IsNullOrWhiteSpace(namePrefix)
            ? tenantId.ToString("N")
            : namePrefix.Trim();

        var owner = await EnsureRoleAsync(
            $"{prefix}.tenant-owner",
            TenantOwnerKey,
            UserScope.Tenant,
            tenantId,
            PermissionConstants.TenantOwnerPermissions,
            cancellationToken);

        var manager = await EnsureRoleAsync(
            $"{prefix}.store-manager",
            StoreManagerKey,
            UserScope.Tenant,
            tenantId,
            PermissionConstants.StoreManagerPermissions,
            cancellationToken);

        var cashier = await EnsureRoleAsync(
            $"{prefix}.cashier",
            CashierKey,
            UserScope.Tenant,
            tenantId,
            PermissionConstants.CashierPermissions,
            cancellationToken);

        return new Dictionary<string, ApplicationRole>
        {
            [TenantOwnerKey] = owner,
            [StoreManagerKey] = manager,
            [CashierKey] = cashier
        };
    }

    /// <summary>
    /// Brings every non-deleted tenant's base roles up to date with the current
    /// definitions in <see cref="PermissionConstants"/>. Add-only: permissions are
    /// granted when missing, never removed, so later per-tenant customisation survives.
    /// </summary>
    private async Task SyncTenantBaseRolesAsync(CancellationToken cancellationToken)
    {
        var tenants = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .Where(tenant => !tenant.IsDeleted)
            .Select(tenant => new { tenant.Id, tenant.Slug })
            .ToListAsync(cancellationToken);

        foreach (var tenant in tenants)
        {
            await EnsureTenantRolesAsync(tenant.Id, tenant.Slug, cancellationToken);
        }
    }

    private async Task EnsureVendorRoleAsync(CancellationToken cancellationToken)
    {
        await EnsureRoleAsync(
            VendorRoleName,
            VendorRoleName,
            UserScope.Vendor,
            null,
            PermissionConstants.VendorPermissions,
            cancellationToken);
    }

    private async Task<ApplicationRole> EnsureRoleAsync(
        string roleName,
        string systemRoleKey,
        UserScope scope,
        Guid? tenantId,
        IReadOnlyCollection<string> permissionKeys,
        CancellationToken cancellationToken)
    {
        // Act inside the role's own tenant (or the vendor scope) so RoleManager's lookups
        // go through the user/role query filters rather than around them.
        using var systemContext = _tenantContext.Use(TenantResolutionResult.ForSystem(scope, tenantId));

        var role = await _roleManager.Roles.SingleOrDefaultAsync(
            item => item.TenantId == tenantId && item.SystemRoleKey == systemRoleKey,
            cancellationToken);

        if (role is null)
        {
            var existingByName = await _roleManager.FindByNameAsync(roleName);

            if (existingByName is not null &&
                existingByName.SystemRoleKey is null &&
                existingByName.TenantId == tenantId &&
                existingByName.Scope == scope)
            {
                // Role seeded before SystemRoleKey existed: adopt it once by name.
                existingByName.SystemRoleKey = systemRoleKey;
                await ThrowIfFailedAsync(_roleManager.UpdateAsync(existingByName), roleName);
                role = existingByName;
            }
            else
            {
                // Names are globally unique and embed the slug at creation time, so a
                // reused slug can collide with another tenant's role; fall back to the id.
                // The filtered lookup above cannot see other tenants, so check globally.
                var normalizedName = _roleManager.NormalizeKey(roleName);
                var nameTaken = await _dbContext.Roles
                    .IgnoreQueryFilters()
                    .AnyAsync(item => item.NormalizedName == normalizedName, cancellationToken);

                if (nameTaken && tenantId is not null)
                {
                    roleName = $"{tenantId.Value:N}.{roleName[(roleName.IndexOf('.') + 1)..]}";
                }

                role = new ApplicationRole
                {
                    Id = Guid.NewGuid(),
                    Name = roleName,
                    DisplayName = systemRoleKey,
                    SystemRoleKey = systemRoleKey,
                    Description = $"Seeded {systemRoleKey} role.",
                    Scope = scope,
                    TenantId = tenantId
                };

                await ThrowIfFailedAsync(_roleManager.CreateAsync(role), roleName);
            }
        }

        var permissionScope = scope == UserScope.Vendor
            ? PermissionScope.Vendor
            : PermissionScope.Tenant;

        await AssignPermissionsAsync(role, permissionKeys, permissionScope, tenantId, cancellationToken);

        return role;
    }

    private static async Task ThrowIfFailedAsync(Task<IdentityResult> operation, string roleName)
    {
        var result = await operation;

        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not save role '{roleName}': {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
    }

    private async Task AssignPermissionsAsync(
        ApplicationRole role,
        IReadOnlyCollection<string> permissionKeys,
        PermissionScope scope,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        var permissionIds = await _dbContext.Permissions
            .Where(permission => permissionKeys.Contains(permission.Key))
            .Select(permission => permission.Id)
            .ToListAsync(cancellationToken);

        var existingPermissionIds = await _dbContext.RolePermissions
            .IgnoreQueryFilters()
            .Where(mapping => mapping.RoleId == role.Id)
            .Select(mapping => mapping.PermissionId)
            .ToListAsync(cancellationToken);

        var added = false;

        foreach (var permissionId in permissionIds.Where(id => !existingPermissionIds.Contains(id)))
        {
            _dbContext.RolePermissions.Add(
                RolePermission.Create(role.Id, permissionId, scope, tenantId));
            added = true;
        }

        if (added)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SeedDemoDataAsync(CancellationToken cancellationToken)
    {
        var password = _configuration["Seed:Demo:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning(
                "Demo seeding is enabled but Seed:Demo:Password is not configured. Demo users were not created.");
            return;
        }

        var tenantSlug = _configuration["Seed:Demo:TenantSlug"] ?? "demo";
        var tenant = await _dbContext.Tenants
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Slug == tenantSlug, cancellationToken);

        if (tenant is null)
        {
            tenant = Tenant.Create("Demo Tenant", tenantSlug);
            _dbContext.Tenants.Add(tenant);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var storeSlug = _configuration["Seed:Demo:StoreSlug"] ?? "main";

        var storeExists = await _dbContext.Stores
            .IgnoreQueryFilters()
            .AnyAsync(item => item.TenantId == tenant.Id && item.Slug == storeSlug, cancellationToken);

        if (!storeExists)
        {
            _dbContext.Stores.Add(Store.Create(
                tenant.Id,
                "Demo Main Store",
                storeSlug,
                _configuration["Seed:Demo:CurrencyCode"] ?? "USD",
                _configuration["Seed:Demo:TimeZoneId"] ?? "UTC"));
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var tenantRoles = await EnsureTenantRolesAsync(tenant.Id, tenant.Slug, cancellationToken);

        await EnsureUserAsync(
            _configuration["Seed:Demo:OwnerEmail"] ?? "owner@demo.local",
            password,
            UserScope.Tenant,
            tenant.Id,
            "Demo",
            "Owner",
            tenantRoles[TenantOwnerKey].Name!,
            cancellationToken);

        await EnsureUserAsync(
            _configuration["Seed:Demo:CashierEmail"] ?? "cashier@demo.local",
            password,
            UserScope.Tenant,
            tenant.Id,
            "Demo",
            "Cashier",
            tenantRoles[CashierKey].Name!,
            cancellationToken);

        await EnsureUserAsync(
            _configuration["Seed:Demo:VendorEmail"] ?? "admin@platform.local",
            password,
            UserScope.Vendor,
            null,
            "Platform",
            "Admin",
            VendorRoleName,
            cancellationToken);
    }

    private async Task EnsureUserAsync(
        string email,
        string password,
        UserScope scope,
        Guid? tenantId,
        string firstName,
        string lastName,
        string roleName,
        CancellationToken cancellationToken)
    {
        using var systemContext = _tenantContext.Use(TenantResolutionResult.ForSystem(scope, tenantId));

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _userManager.FindByEmailAsync(normalizedEmail);

        // The lookup above only sees this tenant (or the vendor scope). Email is unique
        // platform-wide, so fail clearly instead of on the database's unique index.
        if (user is null)
        {
            var upperEmail = _userManager.NormalizeEmail(normalizedEmail);
            var takenElsewhere = await _dbContext.Users
                .IgnoreQueryFilters()
                .AnyAsync(item => item.NormalizedEmail == upperEmail, cancellationToken);

            if (takenElsewhere)
            {
                throw new InvalidOperationException(
                    $"Demo user email '{normalizedEmail}' already belongs to a user in another scope or tenant.");
            }
        }

        if (user is null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = normalizedEmail,
                Email = normalizedEmail,
                EmailConfirmed = true,
                Scope = scope,
                TenantId = tenantId,
                FirstName = firstName,
                LastName = lastName,
                Status = AlcanceOne.Domain.Identity.UserStatus.Active,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };

            var createResult = await _userManager.CreateAsync(user, password);

            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not create demo user '{normalizedEmail}': {string.Join("; ", createResult.Errors.Select(error => error.Description))}");
            }
        }

        if (!await _userManager.IsInRoleAsync(user, roleName))
        {
            var roleResult = await _userManager.AddToRoleAsync(user, roleName);

            if (!roleResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Could not assign role '{roleName}' to '{normalizedEmail}'.");
            }
        }
    }
}
