using Microsoft.AspNetCore.Authorization;

namespace AlcanceOne.Web.Authorization;

public sealed record TenantScopeRequirement : IAuthorizationRequirement;

public sealed record VendorScopeRequirement : IAuthorizationRequirement;

public sealed record PermissionRequirement(string PermissionKey) : IAuthorizationRequirement;
