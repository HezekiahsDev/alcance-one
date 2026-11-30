using System.Text.Json;
using AlcanceOne.Application.Identity;
using AlcanceOne.Domain.Audit;
using AlcanceOne.Infrastructure.Persistence;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class AuditService : IAuditService
{
    private readonly AppDbContext _dbContext;

    public AuditService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken = default)
    {
        var metadata = entry.Metadata is null
            ? null
            : JsonSerializer.Serialize(entry.Metadata);

        var auditLog = AuditLog.Create(
            entry.Scope,
            entry.TenantId,
            entry.ActorUserId,
            entry.Action,
            entry.EntityType,
            entry.EntityId,
            metadata);

        _dbContext.AuditLogs.Add(auditLog);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
