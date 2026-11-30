namespace AlcanceOne.Application.Identity;

public sealed record RefreshTokenResult(string Token, DateTimeOffset ExpiresAtUtc);

public interface IRefreshTokenService
{
    Task<RefreshTokenResult> IssueAsync(
        Guid userId,
        string? createdByIp = null,
        CancellationToken cancellationToken = default);

    Task<(RefreshTokenResult Token, Guid UserId)> RotateAsync(
        string rawToken,
        string? createdByIp = null,
        CancellationToken cancellationToken = default);

    Task RevokeAsync(
        string rawToken,
        CancellationToken cancellationToken = default);
}
