namespace AlcanceOne.Application.MultiTenancy;

public interface ITenantResolver
{
    Task<TenantResolutionResult> ResolveAsync(
        TenantResolutionRequest request,
        CancellationToken cancellationToken = default);
}
