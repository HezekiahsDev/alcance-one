using System.Security.Claims;
using System.Text;
using AlcanceOne.Application.Authorization;
using AlcanceOne.Application.Identity;
using AlcanceOne.Application.MultiTenancy;
using AlcanceOne.Infrastructure.Authorization;
using AlcanceOne.Infrastructure.Identity;
using AlcanceOne.Infrastructure.MultiTenancy;
using AlcanceOne.Infrastructure.Persistence;
using AlcanceOne.Web.Authorization;
using AlcanceOne.Web.Endpoints;
using AlcanceOne.Web.Middleware;
using AlcanceOne.Web.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Jwt:Key is not configured.");

if (jwtKey.Length < 32 && !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters outside Development.");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "AlcanceOne",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "AlcanceOne.Client",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "name",
            RoleClaimType = ClaimTypes.Role
        };
    });

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<StorefrontOptions>(builder.Configuration.GetSection(StorefrontOptions.SectionName));
builder.Services.AddMemoryCache();
builder.Services.AddAuthRateLimiting(builder.Configuration);

builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<ITenantResolver, TenantResolver>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IdentityLookup>();
builder.Services.AddScoped<IAccessTokenService, JwtTokenService>();
builder.Services.AddScoped<IRefreshTokenService, RefreshTokenService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<PermissionSeeder>();
builder.Services.AddScoped<IdentitySeeder>();
builder.Services.AddSingleton<DatabaseInitializer>();

builder.Services.AddScoped<IAuthorizationHandler, TenantScopeHandler>();
builder.Services.AddScoped<IAuthorizationHandler, VendorScopeHandler>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionHandler>();

builder.Services
    .AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy(AuthorizationPolicies.TenantAccess, policy =>
        policy.Requirements.Add(new TenantScopeRequirement()))
    .AddPolicy(AuthorizationPolicies.VendorAccess, policy =>
        policy.Requirements.Add(new VendorScopeRequirement()))
    .AddPolicy(AuthorizationPolicies.CanManageUsers, policy =>
    {
        policy.Requirements.Add(new TenantScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.UsersManage));
    })
    .AddPolicy(AuthorizationPolicies.CanManageTenantSettings, policy =>
    {
        policy.Requirements.Add(new TenantScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.TenantSettingsManage));
    })
    .AddPolicy(AuthorizationPolicies.CanReadStores, policy =>
    {
        policy.Requirements.Add(new TenantScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.StoresRead));
    })
    .AddPolicy(AuthorizationPolicies.CanReadAnalytics, policy =>
    {
        policy.Requirements.Add(new TenantScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.AnalyticsRead));
    })
    .AddPolicy(AuthorizationPolicies.CanExportAnalytics, policy =>
    {
        policy.Requirements.Add(new TenantScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.AnalyticsExport));
    })
    .AddPolicy(AuthorizationPolicies.CanManagePlatformTenants, policy =>
    {
        policy.Requirements.Add(new VendorScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.PlatformTenantsManage));
    })
    .AddPolicy(AuthorizationPolicies.CanReadPlatformAnalytics, policy =>
    {
        policy.Requirements.Add(new VendorScopeRequirement());
        policy.Requirements.Add(new PermissionRequirement(PermissionConstants.PlatformAnalyticsRead));
    });

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAuthEndpoints();
app.MapTenantEndpoints();
app.MapVendorEndpoints();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
}

app.Run();

public partial class Program
{
}
