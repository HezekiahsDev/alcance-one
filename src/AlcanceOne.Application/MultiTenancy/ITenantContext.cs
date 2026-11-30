using AlcanceOne.Domain.Common;

namespace AlcanceOne.Application.MultiTenancy;

public interface ITenantContext
{
    Guid? TenantId { get; }

    UserScope Scope { get; }

    Guid? UserId { get; }

    Guid? StoreId { get; }

    void Apply(TenantResolutionResult result);

    void Clear();
}
