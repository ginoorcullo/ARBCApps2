using Identity.Application.Accounts;
using Identity.Application.Accounts.SetAccountActive;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>Shutting someone out in one step, and letting them back in with the same roles.</summary>
public class SetAccountActiveCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _hubAdmin = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _hubAdmin = _context.SignInHubAdmin();
    }

    private Task<Result<AccountDto>> SetAsync(Guid accountId, bool? isActive) =>
        new SetAccountActiveCommandHandler(
                _context.Users,
                _context.HubAdmins,
                _context.RefreshTokens,
                _context.ResetCodes,
                _context.UnitOfWork,
                _context.CurrentUser,
                _context.Time,
                _context.SecurityLog)
            .Handle(new SetAccountActiveCommand(accountId, isActive), CancellationToken.None);

    private RefreshToken AddSession(User user)
    {
        _context.SessionTokens.Create(user, Guid.NewGuid(), _context.Time.UtcNow.AddDays(7));
        return _context.RefreshTokens.Tokens[^1];
    }

    private PasswordResetCode AddCode(User user, bool requestedByAdmin)
    {
        PasswordResetCode code = PasswordResetCode.Issue(
            user.Id, _context.Secrets.Create().Hash, _context.Time.UtcNow.AddMinutes(30), requestedByAdmin);
        _context.ResetCodes.Add(code);
        return code;
    }

    [Test]
    public async Task TurningOff_EndsEverySessionAndCancelsTheCodes_OfThatPersonOnly()
    {
        User ana = _context.AddUser();
        User ben = _context.AddUser("ben");
        RefreshToken[] anasSessions = [AddSession(ana), AddSession(ana)];
        PasswordResetCode[] anasCodes = [AddCode(ana, requestedByAdmin: true), AddCode(ana, requestedByAdmin: false)];
        RefreshToken bensSession = AddSession(ben);
        PasswordResetCode bensCode = AddCode(ben, requestedByAdmin: true);

        Result<AccountDto> result = await SetAsync(ana.Id, false);

        DateTimeOffset now = _context.Time.UtcNow;
        Assert.Multiple(() =>
        {
            Assert.That(result.Value.IsActive, Is.False);
            Assert.That(result.Value.Roles["conference"], Is.EqualTo("Host"), "The roles are kept.");
            Assert.That(ana.IsActive, Is.False);
            Assert.That(anasSessions.Select(token => token.RevokedAt), Is.All.EqualTo(now));
            Assert.That(anasCodes.Select(code => code.CancelledAt), Is.All.EqualTo(now));
            Assert.That(ben.IsActive, Is.True);
            Assert.That(bensSession.IsUsable(now), Is.True);
            Assert.That(bensCode.IsUsable(now), Is.True);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1), "All or nothing.");
            Assert.That(_context.Apps.Hub.Version, Is.Zero, "Nobody stopped being a hub admin.");
            Assert.That(
                _context.SecurityLog.Events, Is.EqualTo(new[] { $"AccountTurnedOff:{ana.Id}:{_hubAdmin.Id}" }));
        });
    }

    [Test]
    public async Task TurningOn_BringsBackTheSameRoles_ButNotTheSessions()
    {
        User ana = _context.AddUser(conferenceRole: "Speaker");
        RefreshToken session = AddSession(ana);
        await SetAsync(ana.Id, false);
        _context.SecurityLog.Events.Clear();

        Result<AccountDto> result = await SetAsync(ana.Id, true);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.IsActive, Is.True);
            Assert.That(result.Value.Roles, Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Speaker" }));
            Assert.That(session.IsUsable(_context.Time.UtcNow), Is.False);
            Assert.That(
                _context.SecurityLog.Events, Is.EqualTo(new[] { $"AccountTurnedOn:{ana.Id}:{_hubAdmin.Id}" }));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task AlreadyAsAsked_ChangesNothing(bool isActive)
    {
        User ana = _context.AddUser();
        if (!isActive)
        {
            ana.TurnOff();
        }

        Result<AccountDto> result = await SetAsync(ana.Id, isActive);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.IsActive, Is.EqualTo(isActive));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task UnknownAccount_IsNotFound()
    {
        Result<AccountDto> result = await SetAsync(Guid.NewGuid(), false);

        Assert.That(result.Error, Is.EqualTo(AccountErrors.NotFound));
    }

    [Test]
    public async Task AHubAdmin_WithAnotherOneLeft_IsTurnedOff_AndRaisesTheVersion()
    {
        User second = _context.AddHubAdmin("second");

        Result<AccountDto> result = await SetAsync(second.Id, false);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.IsActive, Is.False);
            Assert.That(_context.Apps.Hub.Version, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task TheLastHubAdmin_StaysOn_AndStaysSignedIn()
    {
        _context.AddHubAdmin("second").TurnedOff();
        RefreshToken session = AddSession(_hubAdmin);

        Result<AccountDto> result = await SetAsync(_hubAdmin.Id, false);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.LastHubAdmin));
            Assert.That(_hubAdmin.IsActive, Is.True);
            Assert.That(session.IsUsable(_context.Time.UtcNow), Is.True);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task ThePersonRenewsAtTheSameMoment_TheHubAdminIsNotToldToSignIn()
    {
        User ana = _context.AddUser();
        _context.UnitOfWork.FailWith = AuthErrors.InvalidRefreshToken;

        Result<AccountDto> result = await SetAsync(ana.Id, false);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.ChangedByOthers));
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task AnyOtherFailedSave_IsReturnedUnchanged()
    {
        User ana = _context.AddUser();
        _context.UnitOfWork.FailWith = AuthErrors.EmailInUse;

        Result<AccountDto> result = await SetAsync(ana.Id, false);

        Assert.That(result.Error, Is.EqualTo(AuthErrors.EmailInUse));
    }

    [Test]
    public void WithoutAValue_NothingIsTurnedOff()
    {
        User ana = _context.AddUser();

        Assert.That(async () => await SetAsync(ana.Id, null), Throws.InvalidOperationException);
        Assert.That(ana.IsActive, Is.True);
    }
}
