namespace AlcanceOne.Application.Identity;

public interface IAccessTokenService
{
    string CreateAccessToken(TokenUser user, IReadOnlyCollection<string> roles);

    DateTimeOffset GetAccessTokenExpiry();
}
