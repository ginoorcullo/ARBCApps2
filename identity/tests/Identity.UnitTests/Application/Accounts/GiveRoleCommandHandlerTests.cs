using Identity.Application.Accounts;
using Identity.Application.Accounts.GiveRole;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>Giving a role, or replacing the one someone had in that app.</summary>
public class GiveRoleCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _hubAdmin = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _hubAdmin = _context.SignInHubAdmin();
    }

    private Task<Result<AccountDto>> GiveAsync(Guid accountId, string appCode, string role) =>
        new GiveRoleCommandHandler(
                _context.Users,
                _context.Apps,
                _context.HubAdmins,
                _context.UnitOfWork,
                _context.CurrentUser,
                _context.SecurityLog)
            .Handle(new GiveRoleCommand(accountId, appCode, role), CancellationToken.None);

    [Test]
    public async Task AFirstRoleInAnApp_IsGiven()
    {
        User ana = _context.AddUser(conferenceRole: null);

        Result<AccountDto> result = await GiveAsync(ana.Id, "conference", "Speaker");

        Assert.Multiple(() =>
        {
            Assert.That(ana.RoleIn("conference"), Is.EqualTo("Speaker"));
            Assert.That(result.Value.Id, Is.EqualTo(ana.Id));
            Assert.That(result.Value.Roles, Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Speaker" }));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(
                _context.SecurityLog.Events,
                Is.EqualTo(new[] { $"RoleGiven:{ana.Id}:conference:Speaker:{_hubAdmin.Id}" }));
        });
    }

    [Test]
    public async Task ASecondRoleInTheSameApp_ReplacesTheFirst_AndKeepsOtherApps()
    {
        User ana = _context.AddUser(conferenceRole: "Host");
        _context.GiveRole(ana, App.HubCode, AppRole.HubAdmin);

        Result<AccountDto> result = await GiveAsync(ana.Id, "conference", "Speaker");

        Assert.Multiple(() =>
        {
            Assert.That(
                result.Value.Roles,
                Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Speaker", ["hub"] = "Admin" }));
            Assert.That(
                _context.SecurityLog.Events,
                Is.EqualTo(new[] { $"RoleChanged:{ana.Id}:conference:Host:Speaker:{_hubAdmin.Id}" }));
            Assert.That(_context.Apps.Hub.Version, Is.Zero, "Nobody stopped being a hub admin.");
        });
    }

    [Test]
    public async Task TheRoleTheyAlreadyHave_ChangesNothing()
    {
        User ana = _context.AddUser(conferenceRole: "Host");

        Result<AccountDto> result = await GiveAsync(ana.Id, "conference", "Host");

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Roles["conference"], Is.EqualTo("Host"));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task HubAdmin_CanBeGivenLikeAnyRole()
    {
        User ana = _context.AddUser();

        await GiveAsync(ana.Id, App.HubCode, AppRole.HubAdmin);

        Assert.That(ana.IsHubAdmin, Is.True);
    }

    [Test]
    public async Task UnknownAccount_IsNotFound()
    {
        Result<AccountDto> result = await GiveAsync(Guid.NewGuid(), "conference", "Host");

        Assert.That(result.Error, Is.EqualTo(AccountErrors.NotFound));
    }

    [TestCase("hymns", "Admin")]
    [TestCase("conference", "Boss")]
    [TestCase("Conference", "Host")]
    [TestCase("hub", "Host")]
    public async Task UnknownAppOrRole_IsRefused(string appCode, string role)
    {
        User ana = _context.AddUser(conferenceRole: "Speaker");

        Result<AccountDto> result = await GiveAsync(ana.Id, appCode, role);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.UnknownRole));
            Assert.That(ana.RoleIn("conference"), Is.EqualTo("Speaker"));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task FailedSave_IsReturnedAndNotLoggedAsDone()
    {
        User ana = _context.AddUser();
        _context.UnitOfWork.FailWith = AccountErrors.ChangedByOthers;

        Result<AccountDto> result = await GiveAsync(ana.Id, "conference", "Speaker");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.ChangedByOthers));
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    // The hub has one role today. These two make sure that a second one can't be used to get rid of the last hub admin.

    [Test]
    public async Task AnotherRoleInTheHub_ForTheLastHubAdmin_IsRefused()
    {
        _context.Apps.Hub.AddRole("Viewer", "Viewer");

        Result<AccountDto> result = await GiveAsync(_hubAdmin.Id, App.HubCode, "Viewer");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.LastHubAdmin));
            Assert.That(_hubAdmin.IsHubAdmin, Is.True);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        });
    }

    [Test]
    public async Task AnotherRoleInTheHub_WithAnotherHubAdminLeft_RaisesTheVersion()
    {
        _context.Apps.Hub.AddRole("Viewer", "Viewer");
        _context.AddHubAdmin("second");

        Result<AccountDto> result = await GiveAsync(_hubAdmin.Id, App.HubCode, "Viewer");

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Roles[App.HubCode], Is.EqualTo("Viewer"));
            Assert.That(_context.Apps.Hub.Version, Is.EqualTo(1));
        });
    }
}
