using AlcanceOne.Domain.Common;
using AlcanceOne.Domain.MultiTenancy;

namespace AlcanceOne.Domain.Tests.MultiTenancy;

public class TenantTests
{
    [Fact]
    public void Create_NormalizesSlugAndSetsActiveStatus()
    {
        var tenant = Tenant.Create("Demo Tenant", " Demo Tenant ");

        Assert.NotEqual(Guid.Empty, tenant.Id);
        Assert.Equal("Demo Tenant", tenant.Name);
        Assert.Equal("demo-tenant", tenant.Slug);
        Assert.Equal(TenantStatus.Active, tenant.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Invalid Slug")]
    [InlineData("-starts-with-hyphen")]
    [InlineData("ends-with-hyphen-")]
    public void Create_RejectsInvalidSlug(string slug)
    {
        Assert.Throws<ArgumentException>(() => Tenant.Create("Demo Tenant", slug));
    }

    [Fact]
    public void SetStatus_UpdatesStatusAndTimestamp()
    {
        var tenant = Tenant.Create("Demo Tenant", "demo");

        tenant.SetStatus(TenantStatus.Suspended);

        Assert.Equal(TenantStatus.Suspended, tenant.Status);
        Assert.NotNull(tenant.UpdatedAtUtc);
    }

    [Fact]
    public void SoftDelete_MarksDeleted()
    {
        var tenant = Tenant.Create("Demo Tenant", "demo");

        tenant.SoftDelete();

        Assert.True(tenant.IsDeleted);
        Assert.NotNull(tenant.DeletedAtUtc);
    }
}
