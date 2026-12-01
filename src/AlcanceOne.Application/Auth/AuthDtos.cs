using System.Text.Json.Serialization;
using AlcanceOne.Domain.Common;

namespace AlcanceOne.Application.Auth;

public sealed record LoginRequest(string Email, string Password);

/// <summary>
/// A short-lived access token. The refresh token is never in a response body: it is
/// set as an HttpOnly cookie by login and refresh (see ADR 0008).
/// </summary>
public sealed record AccessTokenResponse(string AccessToken, DateTimeOffset ExpiresAtUtc);

public sealed record UserInfo(
    Guid Id,
    string Email,
    string DisplayName,
    [property: JsonConverter(typeof(JsonStringEnumConverter<UserScope>))] UserScope Scope,
    Guid? TenantId,
    IReadOnlyList<string> Roles);

public sealed record LoginResponse(AccessTokenResponse Token, UserInfo User);

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string DisplayName,
    [property: JsonConverter(typeof(JsonStringEnumConverter<UserScope>))] UserScope Scope,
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
