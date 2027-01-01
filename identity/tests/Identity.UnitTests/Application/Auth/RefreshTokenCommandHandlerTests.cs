using Identity.Application.Auth;
using Identity.Application.Auth.Refresh;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Auth;

/// <summary>Rotate within a fixed session, and end the session on reuse.</summary>
public class RefreshTokenCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _user = null!;
    private Guid _sessionId;
    private DateTimeOffset _sessionEnd;
    private string _firstToken = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _user = _context.AddUser();
        _sessionId = Guid.CreateVersion7();
        _sessionEnd = _context.Time.UtcNow.AddDays(_context.Options.SessionDays);
        _firstToken = _context.SessionTokens.Create(_user, _sessionId, _sessionEnd).Tokens.RefreshToken;
    }

    private RefreshTokenCommandHandler Handler() => new(
        _context.RefreshTokens,
        _context.Users,
        _context.Secrets,
        _context.SessionTokens,
        _context.UnitOfWork,
        _context.Time,
        _context.SecurityLog);

    private Task<Result<AuthTokens>> RefreshAsync(string token) =>
        Handler().Handle(new RefreshTokenCommand(token), CancellationToken.None);

    private RefreshToken Stored(string plainToken) =>
        _context.RefreshTokens.Tokens.Single(token => token.TokenHash == _context.Secrets.Hash(plainToken));

    [Test]
    public async Task ValidToken_ReturnsNewPairInTheSameSession_AndUsesTheOldToken()
    {
        _context.Time.Advance(TimeSpan.FromHours(2));

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        RefreshToken old = Stored(_firstToken);
        RefreshToken replacement = Stored(result.Value.RefreshToken);
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.RefreshToken, Is.Not.EqualTo(_firstToken));
            Assert.That(result.Value.AccessToken, Does.Contain(_sessionId.ToString()));
            Assert.That(result.Value.RefreshTokenExpiresAt, Is.EqualTo(_sessionEnd));
            Assert.That(replacement.SessionId, Is.EqualTo(_sessionId));
            Assert.That(replacement.ExpiresAt, Is.EqualTo(_sessionEnd));
            Assert.That(old.UsedAt, Is.EqualTo(_context.Time.UtcNow));
            Assert.That(old.ReplacedByTokenId, Is.EqualTo(replacement.Id));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ReusedToken_IsRefused_AndRevokesTheWholeSession()
    {
        Result<AuthTokens> first = await RefreshAsync(_firstToken);
        string otherSessionToken = _context.SessionTokens.Create(_user, Guid.CreateVersion7(), _sessionEnd).Tokens.RefreshToken;
        RefreshToken otherSession = Stored(otherSessionToken);

        Result<AuthTokens> reuse = await RefreshAsync(_firstToken);

        Assert.Multiple(() =>
        {
            Assert.That(reuse.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
            Assert.That(
                _context.RefreshTokens.Tokens.Where(token => token.SessionId == _sessionId).Select(token => token.RevokedAt),
                Is.All.Not.Null);
            Assert.That(Stored(first.Value.RefreshToken).RevokedAt, Is.Not.Null);
            Assert.That(otherSession.RevokedAt, Is.Null, "Another session of the same user is left alone.");
            Assert.That(_context.SecurityLog.Events, Does.Contain($"RefreshTokenReuseDetected:{_user.Id}:{_sessionId}"));
        });
    }

    [Test]
    public async Task AfterReuse_TheNewestTokenIsRefusedToo()
    {
        Result<AuthTokens> first = await RefreshAsync(_firstToken);
        await RefreshAsync(_firstToken);

        Result<AuthTokens> newest = await RefreshAsync(first.Value.RefreshToken);

        Assert.That(newest.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }

    [Test]
    public async Task ExpiredToken_IsRefused()
    {
        _context.Time.UtcNow = _sessionEnd;

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }

    [Test]
    public async Task RevokedToken_IsRefused()
    {
        Stored(_firstToken).Revoke(_context.Time.UtcNow);

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }

    [Test]
    public async Task UnknownToken_IsRefused_WithoutSaving()
    {
        Result<AuthTokens> result = await RefreshAsync("never-issued");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task DeletedUser_IsRefused()
    {
        _context.Users.Users.Remove(_user);

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }

    [Test]
    public async Task TurnedOffUser_IsRefused_AndTheTokenStaysUnused()
    {
        _user.TurnedOff();

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
            Assert.That(Stored(_firstToken).WasUsed, Is.False);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task LockedUser_CanStillRenew()
    {
        _user.RecordFailedSignIn(_context.Time.UtcNow, maxAttempts: 1, TimeSpan.FromMinutes(15));

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task ChangedRoles_AreInTheNewAccessToken()
    {
        // The handler must read the user again on every refresh instead of copying the old token's roles.
        _context.GiveRole(_user, "conference", "Speaker");
        _context.GiveRole(_user, "hub", "Admin");

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.That(result.Value.AccessToken, Does.EndWith(":conference=Speaker:hub=Admin"));
    }

    [Test]
    public async Task ConcurrentUseAtSave_ReturnsTheSaveFailure()
    {
        _context.UnitOfWork.FailWith = AuthErrors.InvalidRefreshToken;

        Result<AuthTokens> result = await RefreshAsync(_firstToken);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }
}
