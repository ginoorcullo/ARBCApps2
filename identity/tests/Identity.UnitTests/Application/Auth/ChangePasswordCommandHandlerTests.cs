using Identity.Application.Auth.ChangePassword;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Auth;

/// <summary>Change my password; other sessions end, mine stays.</summary>
public class ChangePasswordCommandHandlerTests
{
    private const string Current = "correct-password";
    private const string New = "brand-new-password";
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _user = null!;
    private Guid _mySession;
    private Guid _otherSession;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _user = _context.AddUser(password: Current);
        _mySession = Guid.CreateVersion7();
        _otherSession = Guid.CreateVersion7();
        DateTimeOffset end = _context.Time.UtcNow.AddDays(7);
        _context.SessionTokens.Create(_user, _mySession, end);
        _context.SessionTokens.Create(_user, _otherSession, end);
        _context.CurrentUser.SignIn(_user.Id, _mySession);
    }

    private ChangePasswordCommandHandler Handler() => new(
        _context.Users,
        _context.RefreshTokens,
        _context.Hasher,
        _context.UnitOfWork,
        _context.CurrentUser,
        _context.Options,
        _context.Time,
        _context.SecurityLog);

    private Task<Result> ChangeAsync(string current = Current, string newPassword = New) =>
        Handler().Handle(new ChangePasswordCommand(current, newPassword), CancellationToken.None);

    private RefreshToken TokenOf(Guid sessionId) => _context.RefreshTokens.Tokens.Single(token => token.SessionId == sessionId);

    [Test]
    public async Task Success_ReplacesTheHash_EndsOtherSessions_KeepsMine()
    {
        Result result = await ChangeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_user.Details.Password, Is.EqualTo($"hashed:{New}"));
            Assert.That(TokenOf(_otherSession).RevokedAt, Is.EqualTo(_context.Time.UtcNow));
            Assert.That(TokenOf(_mySession).RevokedAt, Is.Null);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.SecurityLog.Events, Does.Contain($"PasswordChanged:{_user.Id}"));
        });
    }

    [Test]
    public async Task Success_ClearsEarlierFailures()
    {
        await ChangeAsync(current: "wrong-password");

        await ChangeAsync();

        Assert.That(_user.FailedSignInCount, Is.Zero);
    }

    [Test]
    public async Task WrongCurrentPassword_IsRefused_AndCountsTowardLockout()
    {
        Result result = await ChangeAsync(current: "wrong-password");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.CurrentPasswordIncorrect));
            Assert.That(_user.FailedSignInCount, Is.EqualTo(1));
            Assert.That(_user.Details.Password, Is.EqualTo($"hashed:{Current}"));
            Assert.That(TokenOf(_otherSession).RevokedAt, Is.Null);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1), "The failure count must be saved.");
        });
    }

    [Test]
    public async Task FiveWrongPasswords_LockTheAccount_ThenEvenTheRightOneIsAccountLocked()
    {
        for (int i = 0; i < 5; i++)
        {
            await ChangeAsync(current: "wrong-password");
        }

        Result result = await ChangeAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.AccountLocked));
            Assert.That(_user.Details.Password, Is.EqualTo($"hashed:{Current}"));
            Assert.That(_context.SecurityLog.Events, Does.Contain($"AccountLockedOut:{_user.Id}"));
        });
    }

    [Test]
    public async Task NewEqualsCurrent_IsPasswordUnchanged()
    {
        Result result = await ChangeAsync(newPassword: Current);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.PasswordUnchanged));
            Assert.That(TokenOf(_otherSession).RevokedAt, Is.Null);
        });
    }

    [Test]
    public async Task MissingUser_IsUserNotFound()
    {
        _context.Users.Users.Remove(_user);

        Result result = await ChangeAsync();

        Assert.That(result.Error, Is.EqualTo(AuthErrors.UserNotFound));
    }

    [Test]
    public async Task TurnedOffAccount_IsRefused_WithoutCheckingThePassword()
    {
        _user.TurnedOff();
        int before = _context.Hasher.VerifyCount;

        Result rightPassword = await ChangeAsync();
        Result wrongPassword = await ChangeAsync(current: "wrong-password");

        Assert.Multiple(() =>
        {
            Assert.That(rightPassword.Error, Is.EqualTo(AuthErrors.UserNotFound));
            Assert.That(wrongPassword.Error, Is.EqualTo(AuthErrors.UserNotFound));
            Assert.That(_context.Hasher.VerifyCount, Is.EqualTo(before));
            Assert.That(_user.Details.Password, Is.EqualTo($"hashed:{Current}"));
            Assert.That(_user.FailedSignInCount, Is.Zero);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task SaveFailure_IsReturned()
    {
        _context.UnitOfWork.FailWith = AuthErrors.InvalidRefreshToken;

        Result result = await ChangeAsync();

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
    }
}
