using System.Security.Claims;

namespace AlcanceOne.Application.MultiTenancy;

public sealed record TenantResolutionRequest(
    ClaimsPrincipal? User,
    string? Host,
    string? Path,
    bool IsApiRequest);
