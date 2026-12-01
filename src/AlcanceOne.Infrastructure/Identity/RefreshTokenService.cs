using System.Security.Cryptography;
using System.Text;
using AlcanceOne.Application.Identity;
using AlcanceOne.Domain.Identity;
using AlcanceOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AlcanceOne.Infrastructure.Identity;

public sealed class RefreshTokenService : IRefreshTokenService
{
    private readonly AppDbContext _dbContext;
    private readonly JwtOptions _options;

    public RefreshTokenService(
        AppDbContext dbContext,
        IOptions<JwtOptions> options)
    {
        _dbContext = dbContext;
        _options = options.Value;
    }

    public async Task<RefreshTokenResult> IssueAsync(
        Guid userId,
        string? createdByIp = null,
        CancellationToken cancellationToken = default)
    {
        var rawToken = GenerateToken();
        var entity = CreateEntity(userId, rawToken, Guid.NewGuid(), createdByIp);

        _dbContext.RefreshTokens.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new RefreshTokenResult(rawToken, entity.ExpiresAtUtc);
    }

    public async Task<(RefreshTokenResult Token, Guid UserId)> RotateAsync(
        string rawToken,
        string? createdByIp = null,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = Hash(rawToken);
        var now = DateTimeOffset.UtcNow;

        var token = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.TokenHash == tokenHash, cancellationToken)
            ?? throw new UnauthorizedAccessException("Invalid refresh token.");

        if (!token.IsActiveAt(now))
        {
            if (token.ReplacedByTokenId.HasValue)
            {
                await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
            }

            throw new UnauthorizedAccessException("Invalid refresh token.");
        }

        // Refresh runs before any tenant is known, so read the user past the tenant filter.
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == token.UserId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Invalid refresh token.");

        if (user.Status != UserStatus.Active)
        {
            throw new UnauthorizedAccessException("User is not active.");
        }

        var nextRawToken = GenerateToken();
        var nextToken = CreateEntity(user.Id, nextRawToken, token.FamilyId, createdByIp);

        await using (var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken))
        {
            // Claim the token atomically. Concurrent requests presenting the same token
            // block on the row lock; once the winner commits, PostgreSQL re-checks the
            // WHERE clause for them and they update zero rows.
            var claimed = await _dbContext.RefreshTokens
                .IgnoreQueryFilters()
                .Where(item => item.Id == token.Id && item.RevokedAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(item => item.RevokedAtUtc, (DateTimeOffset?)now)
                        .SetProperty(item => item.ReplacedByTokenId, (Guid?)nextToken.Id),
                    cancellationToken);

            if (claimed == 1)
            {
                _dbContext.RefreshTokens.Add(nextToken);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                return (new RefreshTokenResult(nextRawToken, nextToken.ExpiresAtUtc), user.Id);
            }
        }

        // Another request rotated this token first. That is indistinguishable from a
        // stolen token being replayed, so treat it as reuse (ADR 0003) and revoke the family.
        await RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
        throw new UnauthorizedAccessException("Invalid refresh token.");
    }

    public async Task RevokeAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = Hash(rawToken);

        var token = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.TokenHash == tokenHash, cancellationToken);

        if (token is null || token.RevokedAtUtc is not null)
        {
            return;
        }

        token.Revoke(null, DateTimeOffset.UtcNow);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private RefreshToken CreateEntity(
        Guid userId,
        string rawToken,
        Guid familyId,
        string? createdByIp)
    {
        return RefreshToken.Create(
            userId,
            Hash(rawToken),
            familyId,
            DateTimeOffset.UtcNow.AddDays(_options.RefreshTokenDays),
            createdByIp);
    }

    private async Task RevokeFamilyAsync(
        Guid familyId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var activeTokens = await _dbContext.RefreshTokens
            .IgnoreQueryFilters()
            .Where(token => token.FamilyId == familyId && token.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke(null, now);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string GenerateToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(48);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string Hash(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
