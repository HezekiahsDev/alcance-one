namespace AlcanceOne.Infrastructure.MultiTenancy;

public sealed class StorefrontOptions
{
    public const string SectionName = "Storefront";

    /// <summary>
    /// Domains under which tenant storefronts live as <c>{slug}.{root}</c>, for example
    /// <c>localhost</c> in development. Only a single label directly under a configured
    /// root resolves to a tenant. Empty means host-based resolution is off and only
    /// <c>/s/{slug}</c> paths resolve.
    /// </summary>
    public List<string> RootDomains { get; set; } = [];
}
