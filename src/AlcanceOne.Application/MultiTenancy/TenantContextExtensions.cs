namespace AlcanceOne.Application.MultiTenancy;

public static class TenantContextExtensions
{
    /// <summary>
    /// Applies <paramref name="context"/> until the returned handle is disposed, then
    /// restores whatever context was active before. Used by system code (seeding) that
    /// must act inside a specific tenant or the vendor scope so query filters apply.
    /// </summary>
    public static IDisposable Use(this ITenantContext tenantContext, TenantResolutionResult context)
    {
        var previous = new TenantResolutionResult(
            tenantContext.Scope,
            tenantContext.TenantId,
            tenantContext.UserId,
            tenantContext.StoreId);

        tenantContext.Apply(context);

        return new Restore(tenantContext, previous);
    }

    private sealed class Restore(ITenantContext tenantContext, TenantResolutionResult previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            tenantContext.Apply(previous);
        }
    }
}
