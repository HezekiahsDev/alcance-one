namespace AlcanceOne.Web.Auth;

/// <summary>
/// The staff refresh token lives only in this cookie, never in a response body, so
/// script on the page (including an XSS payload) can never read it. See ADR 0008.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "alcance_one_refresh";

    /// <summary>Only the auth endpoints that need it (refresh, logout) ever receive it.</summary>
    public const string Path = "/api/auth";

    public static void Set(HttpResponse response, string token, DateTimeOffset expiresAtUtc) =>
        response.Cookies.Append(Name, token, CreateOptions(expiresAtUtc));

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var token) && !string.IsNullOrWhiteSpace(token)
            ? token
            : null;

    public static void Clear(HttpResponse response) =>
        response.Cookies.Delete(Name, CreateOptions(expiresAtUtc: null));

    private static CookieOptions CreateOptions(DateTimeOffset? expiresAtUtc) => new()
    {
        HttpOnly = true,
        // Browsers accept Secure cookies on http://localhost, so this holds in development too.
        Secure = true,
        // Never sent on cross-site requests, which blocks cross-site request forgery
        // against refresh and logout.
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAtUtc,
        IsEssential = true
    };
}
