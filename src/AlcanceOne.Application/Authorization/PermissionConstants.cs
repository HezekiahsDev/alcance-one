namespace AlcanceOne.Application.Authorization;

public static class PermissionConstants
{
    public const string TenantSettingsManage = "tenant.settings.manage";
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string StoresRead = "stores.read";
    public const string CatalogRead = "catalog.read";
    public const string CatalogManage = "catalog.manage";
    public const string InventoryRead = "inventory.read";
    public const string InventoryAdjust = "inventory.adjust";
    public const string OrdersRead = "orders.read";
    public const string OrdersManage = "orders.manage";
    public const string OrdersRefund = "orders.refund";
    public const string StorefrontCustomize = "storefront.customize";
    public const string StorefrontPublish = "storefront.publish";
    public const string SupportManage = "support.manage";
    public const string AiConfigure = "ai.configure";
    public const string AutomationManage = "automation.manage";
    public const string AnalyticsRead = "analytics.read";
    public const string AnalyticsExport = "analytics.export";
    public const string AnalyticsConfigure = "analytics.configure";
    public const string BillingManage = "billing.manage";

    public const string PlatformTenantsManage = "platform.tenants.manage";
    public const string PlatformBillingManage = "platform.billing.manage";
    public const string PlatformSettingsManage = "platform.settings.manage";
    public const string PlatformAnalyticsRead = "platform.analytics.read";
    public const string PlatformAuditRead = "platform.audit.read";

    public static readonly IReadOnlyCollection<string> TenantPermissions =
    [
        TenantSettingsManage,
        UsersManage,
        RolesManage,
        StoresRead,
        CatalogRead,
        CatalogManage,
        InventoryRead,
        InventoryAdjust,
        OrdersRead,
        OrdersManage,
        OrdersRefund,
        StorefrontCustomize,
        StorefrontPublish,
        SupportManage,
        AiConfigure,
        AutomationManage,
        AnalyticsRead,
        AnalyticsExport,
        AnalyticsConfigure,
        BillingManage
    ];

    public static readonly IReadOnlyCollection<string> VendorPermissions =
    [
        PlatformTenantsManage,
        PlatformBillingManage,
        PlatformSettingsManage,
        PlatformAnalyticsRead,
        PlatformAuditRead
    ];

    public static readonly IReadOnlyCollection<string> TenantOwnerPermissions = TenantPermissions;

    public static readonly IReadOnlyCollection<string> StoreManagerPermissions =
    [
        StoresRead,
        CatalogRead,
        CatalogManage,
        InventoryRead,
        InventoryAdjust,
        OrdersRead,
        OrdersManage,
        SupportManage,
        StorefrontCustomize,
        AnalyticsRead
    ];

    public static readonly IReadOnlyCollection<string> CashierPermissions =
    [
        StoresRead,
        CatalogRead,
        InventoryRead,
        OrdersRead,
        OrdersManage
    ];
}
