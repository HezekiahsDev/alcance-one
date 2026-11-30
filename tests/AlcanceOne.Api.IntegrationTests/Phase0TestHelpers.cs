using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AlcanceOne.Application.Auth;

namespace AlcanceOne.Api.IntegrationTests;

internal static class Phase0TestHelpers
{
    public static async Task<LoginResponse> LoginAsync(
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
        Assert.False(string.IsNullOrWhiteSpace(login.Tokens.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(login.Tokens.RefreshToken));

        return login;
    }

    public static HttpClient CreateAuthenticatedClient(
        Phase0Fixture fixture,
        LoginResponse login)
    {
        var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", login.Tokens.AccessToken);
        return client;
    }
}
