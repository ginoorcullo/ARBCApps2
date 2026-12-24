using Conference.Domain.Common;
using Conference.Domain.Users;

namespace Conference.UnitTests.Domain.Users;

/// <summary>Refresh token states (data-model.md): usable, used, revoked, expired.</summary>
public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SessionEnd = Now.AddDays(7);

    private static RefreshToken NewToken(Guid? sessionId = null) =>
        RefreshToken.Issue(Guid.CreateVersion7(), sessionId ?? Guid.CreateVersion7(), "hash-1", SessionEnd);

    [Test]
    public void Issue_SetsEveryField()
    {
        Guid userId = Guid.CreateVersion7();
        Guid sessionId = Guid.CreateVersion7();

        RefreshToken token = RefreshToken.Issue(userId, sessionId, "hash-1", SessionEnd);

        Assert.Multiple(() =>
        {
            Assert.That(token.Id.Version, Is.EqualTo(7));
            Assert.That(token.UserId, Is.EqualTo(userId));
            Assert.That(token.SessionId, Is.EqualTo(sessionId));
            Assert.That(token.TokenHash, Is.EqualTo("hash-1"));
            Assert.That(token.ExpiresAt, Is.EqualTo(SessionEnd));
            Assert.That(token.UsedAt, Is.Null);
            Assert.That(token.RevokedAt, Is.Null);
            Assert.That(token.ReplacedByTokenId, Is.Null);
        });
    }

    [Test]
    public void IsUsable_TrueBeforeExpiryFalseAtAndAfter()
    {
        RefreshToken token = NewToken();

        Assert.Multiple(() =>
        {
            Assert.That(token.IsUsable(Now), Is.True);
            Assert.That(token.IsUsable(SessionEnd.AddSeconds(-1)), Is.True);
            Assert.That(token.IsUsable(SessionEnd), Is.False);
            Assert.That(token.IsUsable(SessionEnd.AddDays(1)), Is.False);
        });
    }

    [Test]
    public void Use_SetsUsedAtAndReplacement()
    {
        RefreshToken token = NewToken();
        Guid replacementId = Guid.CreateVersion7();

        Result result = token.Use(Now, replacementId);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(token.UsedAt, Is.EqualTo(Now));
            Assert.That(token.ReplacedByTokenId, Is.EqualTo(replacementId));
            Assert.That(token.WasUsed, Is.True);
            Assert.That(token.IsUsable(Now), Is.False);
        });
    }

    [Test]
    public void Use_OnUsedToken_FailsAndKeepsTheFirstUse()
    {
        RefreshToken token = NewToken();
        Guid firstReplacement = Guid.CreateVersion7();
        token.Use(Now, firstReplacement);

        Result result = token.Use(Now.AddMinutes(1), Guid.CreateVersion7());

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
            Assert.That(token.UsedAt, Is.EqualTo(Now));
            Assert.That(token.ReplacedByTokenId, Is.EqualTo(firstReplacement));
        });
    }

    [Test]
    public void Use_OnRevokedToken_Fails()
    {
        RefreshToken token = NewToken();
        token.Revoke(Now);

        Result result = token.Use(Now, Guid.CreateVersion7());

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
            Assert.That(token.WasUsed, Is.False);
        });
    }

    [Test]
    public void Use_OnExpiredToken_Fails()
    {
        RefreshToken token = NewToken();

        Result result = token.Use(SessionEnd, Guid.CreateVersion7());

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }

    [Test]
    public void Revoke_SetsRevokedAt_AndASecondRevokeKeepsTheFirstTime()
    {
        RefreshToken token = NewToken();

        token.Revoke(Now);
        token.Revoke(Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(token.RevokedAt, Is.EqualTo(Now));
            Assert.That(token.IsUsable(Now), Is.False);
        });
    }

    [Test]
    public void Revoke_OnUsedToken_KeepsItMarkedUsed()
    {
        RefreshToken token = NewToken();
        token.Use(Now, Guid.CreateVersion7());

        token.Revoke(Now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(token.WasUsed, Is.True);
            Assert.That(token.RevokedAt, Is.EqualTo(Now.AddMinutes(1)));
        });
    }
}
