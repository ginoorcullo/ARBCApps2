using Identity.Application.Auth.ResetPassword;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Auth;

/// <summary>Set a new password with a reset code.</summary>
public class ResetPasswordCommandHandlerTests
{
    private const string NewPassword = "a brand new password";
    private const string Code = "plain-reset-code";
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _user = null!;
    private PasswordResetCode _code = null!;

    // Both kinds of code work the same way; only the hourly limit tells them apart.
    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _user = _context.AddUser();
        _code = PasswordResetCode.Issue(_user.Id, _context.Secrets.Hash(Code), _context.Time.UtcNow.AddMinutes(30), requestedByAdmin: true);
        _context.ResetCodes.Add(_code);
    }

    private ResetPasswordCommandHandler Handler() => new(
        _context.ResetCodes,
        _context.Users,
        _context.RefreshTokens,
        _context.Secrets,
        _context.Hasher,
        _context.UnitOfWork,
        _context.Time,
        _context.SecurityLog);

    private Task<Result> ResetAsync(string code = Code) =>
        Handler().Handle(new ResetPasswordCommand(code, NewPassword), CancellationToken.None);

    [Test]
    public async Task ValidCode_SetsThePassword_EndsEverySession_AndClearsTheLockout()
    {
        DateTimeOffset end = _context.Time.UtcNow.AddDays(7);
        _context.SessionTokens.Create(_user, Guid.CreateVersion7(), end);
        _context.SessionTokens.Create(_user, Guid.CreateVersion7(), end);
        for (int i = 0; i < 5; i++)
        {
            _user.RecordFailedSignIn(_context.Time.UtcNow, 5, TimeSpan.FromMinutes(15));
        }

        Result result = await ResetAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_user.Details.Password, Is.EqualTo($"hashed:{NewPassword}"));
            Assert.That(_code.UsedAt, Is.EqualTo(_context.Time.UtcNow));
            Assert.That(_context.RefreshTokens.Tokens.Select(token => token.RevokedAt), Is.All.EqualTo(_context.Time.UtcNow));
            Assert.That(_user.IsLockedOut(_context.Time.UtcNow), Is.False);
            Assert.That(_user.FailedSignInCount, Is.Zero);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.SecurityLog.Events, Does.Contain($"PasswordResetCompleted:{_user.Id}"));
        });
    }

    [Test]
    public async Task UsedCode_IsInvalid()
    {
        await ResetAsync();

        Result second = await ResetAsync();

        Assert.That(second.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
    }

    [Test]
    public async Task ExpiredCode_IsInvalid_AndThePasswordStays()
    {
        _context.Time.Advance(TimeSpan.FromMinutes(30));

        Result result = await ResetAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
            Assert.That(_user.Details.Password, Is.EqualTo("hashed:correct-password"));
        });
    }

    [Test]
    public async Task CancelledCode_IsInvalid()
    {
        _code.Cancel(_context.Time.UtcNow);

        Result result = await ResetAsync();

        Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
    }

    [Test]
    public async Task TurnedOffAccount_GetsTheSameError_AndNothingIsSaved()
    {
        _user.TurnedOff();

        Result result = await ResetAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
            Assert.That(_user.Details.Password, Is.EqualTo("hashed:correct-password"));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task UnknownCode_IsInvalid_WithoutSaving()
    {
        Result result = await ResetAsync("never-issued");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.InvalidResetCode));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }
}
