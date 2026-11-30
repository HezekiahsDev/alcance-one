using System.Security.Claims;
using AlcanceOne.Application.Authorization;

namespace AlcanceOne.Api.IntegrationTests;

internal static class TestPrincipals
{
    public static ClaimsPrincipal TenantA(Guid tenantId)
    {
        var userId = Guid.NewGuid();

        return new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim(ClaimConstants.Scope, UserScopeNames.Tenant),
            new Claim(ClaimConstants.TenantId, tenantId.ToString())
        ], "Test"));
    }

    private static class UserScopeNames
    {
        public const string Tenant = "Tenant";
    }
}
