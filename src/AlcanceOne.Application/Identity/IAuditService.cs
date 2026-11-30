using AlcanceOne.Domain.Common;

namespace AlcanceOne.Application.Identity;

public sealed record AuditEntry(
    UserScope Scope,
    Guid? TenantId,
    Guid? ActorUserId,
    string Action,
    string? EntityType = null,
    string? EntityId = null,
    object? Metadata = null);

public interface IAuditService
{
    Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default);
}
