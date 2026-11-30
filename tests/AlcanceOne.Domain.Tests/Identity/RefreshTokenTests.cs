using AlcanceOne.Domain.Identity;

namespace AlcanceOne.Domain.Tests.Identity;

public class RefreshTokenTests
{
    [Fact]
    public void IsActiveAt_ReturnsTrueForValidToken()
    {
        var token = RefreshToken.Create(
            Guid.NewGuid(),
            "hash",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddDays(7));

        Assert.True(token.IsActiveAt(DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Revoke_SetsRevocationAndReplacement()
    {
        var token = RefreshToken.Create(
            Guid.NewGuid(),
            "hash",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddDays(7));
        var replacementId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        token.Revoke(replacementId, now);

        Assert.Equal(now, token.RevokedAtUtc);
        Assert.Equal(replacementId, token.ReplacedByTokenId);
        Assert.False(token.IsActiveAt(now));
    }

    [Fact]
    public void Create_RejectsPastExpiry()
    {
        Assert.Throws<ArgumentException>(() =>
            RefreshToken.Create(
                Guid.NewGuid(),
                "hash",
                Guid.NewGuid(),
                DateTimeOffset.UtcNow.AddMinutes(-1)));
    }
}
