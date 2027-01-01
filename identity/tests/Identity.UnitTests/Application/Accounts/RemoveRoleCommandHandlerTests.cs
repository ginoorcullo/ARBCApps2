using Identity.Application.Accounts;
using Identity.Application.Accounts.RemoveRole;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>Taking a role away, but never the last hub admin's.</summary>
public class RemoveRoleCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _hubAdmin = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _hubAdmin = _context.SignInHubAdmin();
    }

    private Task<Result<AccountDto>> RemoveAsync(Guid accountId, string appCode) =>
        new RemoveRoleCommandHandler(
                _context.Users, _context.HubAdmins, _context.UnitOfWork, _context.CurrentUser, _context.SecurityLog)
            .Handle(new RemoveRoleCommand(accountId, appCode), CancellationToken.None);

    [Test]
    public async Task TakesAwayOnlyTheRoleInThatApp()
    {
        User ana = _context.AddUser(conferenceRole: "Host");
        _context.GiveRole(ana, App.HubCode, AppRole.HubAdmin);

        Result<AccountDto> result = await RemoveAsync(ana.Id, "conference");

        Assert.Multiple(() =>
        {
            Assert.That(ana.RoleIn("conference"), Is.Null);
            Assert.That(result.Value.Roles, Is.EquivalentTo(new Dictionary<string, string> { ["hub"] = "Admin" }));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(_context.Apps.Hub.Version, Is.Zero, "Nobody stopped being a hub admin.");
            Assert.That(
                _context.SecurityLog.Events,
                Is.EqualTo(new[] { $"RoleRemoved:{ana.Id}:conference:Host:{_hubAdmin.Id}" }));
        });
    }

    [TestCase("hub")]
    [TestCase("hymns")]
    public async Task NoRoleThere_SucceedsWithoutChangingAnything(string appCode)
    {
        User ana = _context.AddUser(conferenceRole: "Host");

        Result<AccountDto> result = await RemoveAsync(ana.Id, appCode);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Roles, Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host" }));
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task UnknownAccount_IsNotFound()
    {
        Result<AccountDto> result = await RemoveAsync(Guid.NewGuid(), "conference");

        Assert.That(result.Error, Is.EqualTo(AccountErrors.NotFound));
    }

    [Test]
    public async Task HubAdmin_WithAnotherOneLeft_IsRemoved_AndRaisesTheVersion()
    {
        User second = _context.AddHubAdmin("second");

        Result<AccountDto> result = await RemoveAsync(second.Id, App.HubCode);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(second.IsHubAdmin, Is.False);
            Assert.That(_context.Apps.Hub.Version, Is.EqualTo(1));
            Assert.That(
                _context.SecurityLog.Events,
                Is.EqualTo(new[] { $"RoleRemoved:{second.Id}:hub:Admin:{_hubAdmin.Id}" }));
        });
    }

    [Test]
    public async Task TheLastHubAdmin_KeepsTheRole()
    {
        Result<AccountDto> result = await RemoveAsync(_hubAdmin.Id, App.HubCode);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.LastHubAdmin));
            Assert.That(_hubAdmin.IsHubAdmin, Is.True);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task FailedSave_IsReturnedAndNotLoggedAsDone()
    {
        User ana = _context.AddUser();
        _context.UnitOfWork.FailWith = AccountErrors.ChangedByOthers;

        Result<AccountDto> result = await RemoveAsync(ana.Id, "conference");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.ChangedByOthers));
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }
}
