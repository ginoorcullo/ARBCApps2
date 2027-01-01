using Identity.Application.Auth.Logout;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Auth;

/// <summary>Sign out ends the session, and never reveals whether the token was known.</summary>
public class LogoutCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _user = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _user = _context.AddUser();
    }

    private LogoutCommandHandler Handler() =>
        new(_context.RefreshTokens, _context.Secrets, _context.UnitOfWork, _context.Time);

    private Task<Result> LogoutAsync(string token) => Handler().Handle(new LogoutCommand(token), CancellationToken.None);

    private string StartSession(Guid sessionId) =>
        _context.SessionTokens.Create(_user, sessionId, _context.Time.UtcNow.AddDays(7)).Tokens.RefreshToken;

    [Test]
    public async Task RevokesEveryActiveTokenInTheSession_AndLeavesOtherSessions()
    {
        Guid sessionId = Guid.CreateVersion7();
        string first = StartSession(sessionId);
        StartSession(sessionId); // A second token in the same session, as after a refresh.
        Guid otherSessionId = Guid.CreateVersion7();
        StartSession(otherSessionId);

        Result result = await LogoutAsync(first);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(
                _context.RefreshTokens.Tokens.Where(token => token.SessionId == sessionId).Select(token => token.RevokedAt),
                Is.All.EqualTo(_context.Time.UtcNow));
            Assert.That(
                _context.RefreshTokens.Tokens.Single(token => token.SessionId == otherSessionId).RevokedAt,
                Is.Null);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task UnknownToken_Succeeds_WithoutSaving()
    {
        Result result = await LogoutAsync("never-issued");

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task AlreadyRevokedToken_Succeeds_AndKeepsTheFirstRevocationTime()
    {
        string token = StartSession(Guid.CreateVersion7());
        await LogoutAsync(token);
        DateTimeOffset firstRevocation = _context.Time.UtcNow;
        _context.Time.Advance(TimeSpan.FromMinutes(5));

        Result result = await LogoutAsync(token);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_context.RefreshTokens.Tokens.Single().RevokedAt, Is.EqualTo(firstRevocation));
        });
    }
}
