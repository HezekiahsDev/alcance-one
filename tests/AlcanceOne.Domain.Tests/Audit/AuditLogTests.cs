using AlcanceOne.Domain.Audit;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Domain.Tests.Audit;

public class AuditLogTests
{
    [Theory]
    [InlineData(UserScope.None)]
    [InlineData(UserScope.Storefront)]
    public void Create_RejectsNonStaffScopes(UserScope scope)
    {
        Assert.Throws<ArgumentException>(() =>
            AuditLog.Create(scope, Guid.NewGuid(), null, "test.action"));
    }

    [Fact]
    public void Create_AcceptsTenantScopeWithTenantId()
    {
        var tenantId = Guid.NewGuid();

        var log = AuditLog.Create(UserScope.Tenant, tenantId, null, "test.action");

        Assert.Equal(tenantId, log.TenantId);
    }
}
