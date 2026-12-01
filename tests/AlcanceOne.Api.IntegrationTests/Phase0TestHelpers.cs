using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AlcanceOne.Application.Auth;
using AlcanceOne.Web.Auth;

namespace AlcanceOne.Api.IntegrationTests;

/// <summary>A successful login: the JSON body plus the refresh token from its HttpOnly cookie.</summary>
public sealed record LoginResult(LoginResponse Response, string RefreshToken)
{
    public string AccessToken => Response.Token.AccessToken;

    public UserInfo User => Response.User;
}

internal static class Phase0TestHelpers
{
    public static async Task<LoginResult> LoginAsync(
        HttpClient client,
        string email,
        string password)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest(email, password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        Assert.False(string.IsNullOrWhiteSpace(login.Token.AccessToken));

        var refreshToken = ReadRefreshCookie(response);
        Assert.False(string.IsNullOrWhiteSpace(refreshToken), "Login did not set the refresh-token cookie.");

        return new LoginResult(login, refreshToken!);
    }

    public static HttpClient CreateAuthenticatedClient(
        Phase0Fixture fixture,
        LoginResult login)
    {
        var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    /// <summary>POSTs to /api/auth/refresh presenting <paramref name="refreshToken"/> as the cookie, as a browser would.</summary>
    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Cookie", $"{RefreshTokenCookie.Name}={refreshToken}");
        return client.SendAsync(request);
    }

    /// <summary>
    /// The refresh-token cookie value set by <paramref name="response"/>; empty when the
    /// response deletes the cookie, null when it does not mention it.
    /// </summary>
    public static string? ReadRefreshCookie(HttpResponseMessage response) =>
        FindRefreshSetCookie(response)?.Split(';', 2)[0][(RefreshTokenCookie.Name.Length + 1)..];

    /// <summary>The full Set-Cookie header for the refresh token, attributes included.</summary>
    public static string? FindRefreshSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(value => value.StartsWith($"{RefreshTokenCookie.Name}=", StringComparison.Ordinal))
            : null;
}
