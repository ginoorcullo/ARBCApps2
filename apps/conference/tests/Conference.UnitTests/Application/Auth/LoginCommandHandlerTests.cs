using Conference.Application.Auth;
using Conference.Application.Auth.Login;
using Conference.UnitTests.Application.Fakes;
using Conference.Domain.Common;
using Conference.Domain.Users;

namespace Conference.UnitTests.Application.Auth;

/// <summary>User Story 1: sign in (FR-007, FR-008, FR-010, FR-011).</summary>
public class LoginCommandHandlerTests
{
    private const string Password = "correct-password";
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new AuthTestContext();

    private LoginCommandHandler Handler() => new(
        _context.Users,
        _context.Hasher,
        _context.SessionTokens,
        _context.UnitOfWork,
        _context.Options,
        _context.Time,
        _context.SecurityLog);

    private Task<Result<AuthTokens>> LoginAsync(string login, string password = Password) =>
        Handler().Handle(new LoginCommand(login, password), CancellationToken.None);

    [TestCase("ana")]
    [TestCase("ANA@EXAMPLE.COM")]
    [TestCase("  ana  ")]
    public async Task CorrectPassword_ByUsernameOrEmail_Succeeds(string login)
    {
        _context.AddUser();

        Result<AuthTokens> result = await LoginAsync(login);

        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task WrongPasswordAndUnknownLogin_ReturnTheSameError()
    {
        _context.AddUser();

        Result<AuthTokens> wrongPassword = await LoginAsync("ana", "wrong-password");
        Result<AuthTokens> unknownLogin = await LoginAsync("nobody");

        Assert.Multiple(() =>
        {
            Assert.That(wrongPassword.Error, Is.EqualTo(AuthErrors.InvalidCredentials));
            Assert.That(unknownLogin.Error, Is.EqualTo(AuthErrors.InvalidCredentials));
        });
    }

    [Test]
    public async Task UnknownLogin_StillChecksAPasswordOnce()
    {
        await LoginAsync("nobody");

        Assert.That(_context.Hasher.VerifyCount, Is.EqualTo(1));
    }

    [Test]
    public async Task FiveWrongPasswords_LockTheAccount_ThenCorrectPasswordIsRefused()
    {
        User user = _context.AddUser();
        for (int i = 0; i < 5; i++)
        {
            await LoginAsync("ana", "wrong-password");
        }

        Result<AuthTokens> result = await LoginAsync("ana");

        Assert.Multiple(() =>
        {
            Assert.That(user.IsLockedOut(_context.Time.GetUtcNow()), Is.True);
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidCredentials));
            Assert.That(_context.SecurityLog.Events, Does.Contain($"AccountLockedOut:{user.Id}"));
        });
    }

    [Test]
    public async Task LockedAccount_StillChecksThePasswordOnce()
    {
        _context.AddUser();
        for (int i = 0; i < 5; i++)
        {
            await LoginAsync("ana", "wrong-password");
        }

        int before = _context.Hasher.VerifyCount;
        Result<AuthTokens> result = await LoginAsync("ana");

        Assert.Multiple(() =>
        {
            Assert.That(_context.Hasher.VerifyCount - before, Is.EqualTo(1));
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidCredentials));
        });
    }

    [Test]
    public async Task LockoutEnds_AfterFifteenMinutes()
    {
        _context.AddUser();
        for (int i = 0; i < 5; i++)
        {
            await LoginAsync("ana", "wrong-password");
        }

        _context.Time.Advance(TimeSpan.FromMinutes(15));
        Result<AuthTokens> result = await LoginAsync("ana");

        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task Success_ResetsTheFailureCount()
    {
        User user = _context.AddUser();
        await LoginAsync("ana", "wrong-password");
        await LoginAsync("ana", "wrong-password");

        await LoginAsync("ana");

        Assert.That(user.FailedSignInCount, Is.Zero);
    }

    [Test]
    public async Task Success_StoresOnlyTheHashOfANewSessionToken()
    {
        User user = _context.AddUser();

        Result<AuthTokens> result = await LoginAsync("ana");

        RefreshToken stored = _context.RefreshTokens.Tokens.Single();
        DateTimeOffset sessionEnd = _context.Time.GetUtcNow().AddDays(7);
        Assert.Multiple(() =>
        {
            Assert.That(stored.UserId, Is.EqualTo(user.Id));
            Assert.That(stored.TokenHash, Is.EqualTo($"hash:{result.Value.RefreshToken}"));
            Assert.That(stored.TokenHash, Is.Not.EqualTo(result.Value.RefreshToken));
            Assert.That(stored.SessionId.Version, Is.EqualTo(7));
            Assert.That(stored.ExpiresAt, Is.EqualTo(sessionEnd));
            Assert.That(result.Value.RefreshTokenExpiresAt, Is.EqualTo(sessionEnd));
            Assert.That(result.Value.AccessToken, Does.StartWith($"access:{user.Id}:{stored.SessionId}"));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.SecurityLog.Events, Does.Contain($"SignInSucceeded:{user.Id}"));
        });
    }

    [Test]
    public async Task SessionEnd_IsInWholeSeconds_SoTheDatabaseStoresItExactly()
    {
        _context.AddUser();
        _context.Time.UtcNow = FixedTimeProvider.DefaultStart.AddTicks(5_290_702); // 0.5290702 s past the minute.

        Result<AuthTokens> result = await LoginAsync("ana");

        Assert.That(result.Value.RefreshTokenExpiresAt, Is.EqualTo(FixedTimeProvider.DefaultStart.AddDays(7)));
    }

    [Test]
    public async Task TwoSignIns_GetDifferentSessions()
    {
        _context.AddUser();

        await LoginAsync("ana");
        await LoginAsync("ana");

        Assert.That(_context.RefreshTokens.Tokens.Select(token => token.SessionId).Distinct().Count(), Is.EqualTo(2));
    }
}
