using AlcanceOne.Domain.Common;

namespace AlcanceOne.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record TokenPair(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAtUtc);

public sealed record UserInfo(
    Guid Id,
    string Email,
    string DisplayName,
    UserScope Scope,
    Guid? TenantId,
    IReadOnlyList<string> Roles);

public sealed record LoginResponse(TokenPair Tokens, UserInfo User);

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    UserScope Scope,
    Guid? TenantId,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public sealed record StoreSummary(
    Guid Id,
    Guid TenantId,
    string Name,
    string Slug,
    string CurrencyCode,
    string TimeZoneId);

public sealed record TenantSummary(
    Guid Id,
    string Name,
    string Slug,
    string Status,
    DateTimeOffset CreatedAtUtc);
