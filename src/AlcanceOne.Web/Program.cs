using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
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
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

// The build-time OpenAPI generator (Microsoft.Extensions.ApiDescription.Server) runs this
// file only up to builder.Build() to read endpoint metadata. It never serves requests or
// touches the database, so it gets a placeholder signing key instead of a real secret.
var isOpenApiDocumentGeneration =
    Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

var jwtKey = isOpenApiDocumentGeneration
    ? "openapi-document-generation-placeholder-signing-key"
    : builder.Configuration["Jwt:Key"]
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

// Enums cross the wire as their names ("Tenant", not 1), for every endpoint.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// OpenAPI 3.0 rather than 3.1: client generators support 3.0 more reliably.
builder.Services.AddOpenApi(options => options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0);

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

// The OpenAPI generator also executes this point (it only stops the host at Run), and
// with no environment set it would migrate/seed whatever ConnectionStrings:Default points
// at. Never touch a database while generating the document.
if (!isOpenApiDocumentGeneration)
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync();
}

app.Run();

public partial class Program
{
}
