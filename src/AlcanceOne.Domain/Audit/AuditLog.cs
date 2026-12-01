using AlcanceOne.Domain.Common;

namespace AlcanceOne.Domain.Audit;

public sealed class AuditLog : BaseEntity<Guid>
{
    private AuditLog()
    {
    }

    public UserScope Scope { get; private set; }

    public Guid? TenantId { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public string Action { get; private set; } = default!;

    public string? EntityType { get; private set; }

    public string? EntityId { get; private set; }

    public string? Metadata { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static AuditLog Create(
        UserScope scope,
        Guid? tenantId,
        Guid? actorUserId,
        string action,
        string? entityType = null,
        string? entityId = null,
        string? metadata = null)
    {
        if (scope is not (UserScope.Tenant or UserScope.Vendor))
        {
            throw new ArgumentException("Audit scope must be Tenant or Vendor.", nameof(scope));
        }

        if (string.IsNullOrWhiteSpace(action))
        {
            throw new ArgumentException("Audit action cannot be empty.", nameof(action));
        }

        if (scope == UserScope.Tenant && tenantId is null)
        {
            throw new ArgumentException("Tenant audit entries require a tenant id.", nameof(tenantId));
        }

        if (scope == UserScope.Vendor && tenantId is not null)
        {
            throw new ArgumentException(
                "Vendor platform audit entries must not carry a tenant id.",
                nameof(tenantId));
        }

        return new AuditLog
        {
            Id = Guid.NewGuid(),
            Scope = scope,
            TenantId = tenantId,
            ActorUserId = actorUserId,
            Action = action.Trim(),
            EntityType = string.IsNullOrWhiteSpace(entityType) ? null : entityType.Trim(),
            EntityId = string.IsNullOrWhiteSpace(entityId) ? null : entityId.Trim(),
            Metadata = string.IsNullOrWhiteSpace(metadata) ? null : metadata,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };
    }
}
