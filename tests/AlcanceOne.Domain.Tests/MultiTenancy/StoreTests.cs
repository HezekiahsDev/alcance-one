using AlcanceOne.Domain.MultiTenancy;

namespace AlcanceOne.Domain.Tests.MultiTenancy;

public class StoreTests
{
    [Fact]
    public void Create_SetsTenantScopeAndStoreDefaults()
    {
        var tenantId = Guid.NewGuid();

        var store = Store.Create(tenantId, "Main Store", " Main Store ", "usd", "Africa/Nairobi");

        Assert.NotEqual(Guid.Empty, store.Id);
        Assert.Equal(tenantId, store.TenantId);
        Assert.Equal("main-store", store.Slug);
        Assert.Equal("USD", store.CurrencyCode);
        Assert.Equal("Africa/Nairobi", store.TimeZoneId);
    }

    [Fact]
    public void Create_RejectsMissingTenant()
    {
        Assert.Throws<ArgumentException>(() =>
            Store.Create(Guid.Empty, "Main Store", "main", "USD", "UTC"));
    }

    [Fact]
    public void Create_RejectsMissingCurrency()
    {
        Assert.Throws<ArgumentException>(() =>
            Store.Create(Guid.NewGuid(), "Main Store", "main", " ", "UTC"));
    }

    [Fact]
    public void SoftDelete_MarksDeleted()
    {
        var store = Store.Create(Guid.NewGuid(), "Main Store", "main", "USD", "UTC");

        store.SoftDelete();

        Assert.True(store.IsDeleted);
        Assert.NotNull(store.DeletedAtUtc);
    }
}
