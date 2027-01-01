using Identity.Application.Auth.ForgotPassword;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Auth;

/// <summary>Request a reset code; the answer never reveals whether the email exists.</summary>
public class ForgotPasswordCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _user = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _user = _context.AddUser();
    }

    private ForgotPasswordCommandHandler Handler() => new(
        _context.Users,
        _context.ResetCodes,
        _context.Secrets,
        _context.ResetSender,
        _context.UnitOfWork,
        _context.Options,
        _context.Time,
        _context.SecurityLog);

    private Task<Result> ForgotAsync(string email = "ana@example.com") =>
        Handler().Handle(new ForgotPasswordCommand(email), CancellationToken.None);

    [Test]
    public async Task KnownEmail_InAnyCase_StoresAHashedCode_AndSendsThePlainOne()
    {
        Result result = await ForgotAsync("  ANA@Example.COM  ");

        PasswordResetCode stored = _context.ResetCodes.Codes.Single();
        SentResetCode sent = _context.ResetSender.Sent.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(stored.UserId, Is.EqualTo(_user.Id));
            Assert.That(stored.CodeHash, Is.EqualTo(_context.Secrets.Hash(sent.Code)));
            Assert.That(stored.CodeHash, Is.Not.EqualTo(sent.Code));
            Assert.That(stored.ExpiresAt, Is.EqualTo(_context.Time.UtcNow.AddMinutes(30)));
            Assert.That(sent.Email, Is.EqualTo("ana@example.com"));
            Assert.That(sent.ExpiresAt, Is.EqualTo(stored.ExpiresAt));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.SecurityLog.Events, Does.Contain($"PasswordResetRequested:{_user.Id}"));
        });
    }

    [Test]
    public async Task UnknownEmail_Succeeds_WithNothingStoredOrSent()
    {
        Result result = await ForgotAsync("nobody@example.com");

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_context.ResetCodes.Codes, Is.Empty);
            Assert.That(_context.ResetSender.Sent, Is.Empty);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Does.Contain("PasswordResetRequested:"));
        });
    }

    [Test]
    public async Task SecondRequest_CancelsTheFirstCode()
    {
        await ForgotAsync();
        _context.Time.Advance(TimeSpan.FromMinutes(1));

        await ForgotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(_context.ResetCodes.Codes[0].CancelledAt, Is.EqualTo(_context.Time.UtcNow));
            Assert.That(_context.ResetCodes.Codes[1].IsUsable(_context.Time.UtcNow), Is.True);
        });
    }

    [Test]
    public async Task FourthRequestWithinAnHour_SendsNothing_ButAfterTheHourItSendsAgain()
    {
        for (int i = 0; i < 3; i++)
        {
            await ForgotAsync();
            _context.Time.Advance(TimeSpan.FromMinutes(10));
        }

        Result fourth = await ForgotAsync();
        int sentWithinTheHour = _context.ResetSender.Sent.Count;
        _context.Time.Advance(TimeSpan.FromMinutes(31)); // The first code is now more than an hour old.
        await ForgotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(fourth.IsSuccess, Is.True);
            Assert.That(sentWithinTheHour, Is.EqualTo(3));
            Assert.That(_context.ResetSender.Sent, Has.Count.EqualTo(4));
        });
    }

    [Test]
    public async Task CodesByAHubAdmin_DontCountTowardTheLimit_ButAreCancelledByANewOne()
    {
        for (int i = 0; i < 3; i++)
        {
            AddCodeByHubAdmin($"handed-over-{i}");
        }

        await ForgotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(_context.ResetSender.Sent, Has.Count.EqualTo(1));
            Assert.That(_context.ResetCodes.Codes.Count(code => code.IsUsable(_context.Time.UtcNow)), Is.EqualTo(1));
            Assert.That(_context.ResetCodes.Codes[^1].RequestedByAdmin, Is.False);
        });
    }

    [Test]
    public async Task WithoutDelivery_NothingChanges_AndTheCodeOfAHubAdminKeepsWorking()
    {
        _context.ResetSender.CanDeliver = false;
        PasswordResetCode handedOver = AddCodeByHubAdmin("handed-over");

        Result result = await ForgotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_context.ResetCodes.Codes, Is.EqualTo(new[] { handedOver }));
            Assert.That(handedOver.IsUsable(_context.Time.UtcNow), Is.True);
            Assert.That(_context.ResetSender.Sent, Is.Empty);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Does.Contain($"PasswordResetRequested:{_user.Id}"));
        });
    }

    [Test]
    public async Task TurnedOffAccount_Succeeds_WithNothingStoredOrSent()
    {
        _user.TurnedOff();

        Result result = await ForgotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(_context.ResetCodes.Codes, Is.Empty);
            Assert.That(_context.ResetSender.Sent, Is.Empty);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    private PasswordResetCode AddCodeByHubAdmin(string plainCode)
    {
        PasswordResetCode code = PasswordResetCode.Issue(
            _user.Id, _context.Secrets.Hash(plainCode), _context.Time.UtcNow.AddMinutes(30), requestedByAdmin: true);
        _context.ResetCodes.Add(code);
        return code;
    }
}
