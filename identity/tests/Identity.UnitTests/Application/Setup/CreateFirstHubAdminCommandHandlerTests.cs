using Identity.Application.Setup.CreateFirstHubAdmin;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Setup;

/// <summary>The hub gets its first admin once, from a new or an existing account.</summary>
public class CreateFirstHubAdminCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _context = new AuthTestContext();

    private Task<Result<FirstHubAdminOutcome>> RunAsync(string username = "ana", string email = "ana@example.com") =>
        new CreateFirstHubAdminCommandHandler(
                _context.Users,
                _context.Apps,
                _context.Hasher,
                _context.UnitOfWork,
                _context.CurrentUser,
                _context.SecurityLog)
            .Handle(
                new CreateFirstHubAdminCommand(username, "Ana", "Reyes", email, "first-password"),
                CancellationToken.None);

    [Test]
    public async Task NoAccountWithThatUsername_CreatesOneWithOnlyTheHubRole()
    {
        Result<FirstHubAdminOutcome> result = await RunAsync();

        User user = _context.Users.Users.Single();
        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(FirstHubAdminOutcome.AccountCreated));
            Assert.That(user.Username, Is.EqualTo("ana"));
            Assert.That(user.Details.Password, Is.EqualTo("hashed:first-password"));
            Assert.That(user.Roles, Has.Count.EqualTo(1));
            Assert.That(user.RoleIn(App.HubCode), Is.EqualTo(AppRole.HubAdmin));
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));
            Assert.That(
                _context.SecurityLog.Events,
                Is.EqualTo(new[]
                {
                    $"AccountCreated:{user.Id}:{SystemIdentity.Id}",
                    $"RoleGiven:{user.Id}:hub:Admin:{SystemIdentity.Id}",
                }));
        });
    }

    [TestCase("ana")]
    [TestCase(" ANA ")]
    public async Task ExistingAccount_GetsTheRoleAndKeepsEverythingElse(string username)
    {
        User user = _context.AddUser(password: "own-password", conferenceRole: "Host");

        Result<FirstHubAdminOutcome> result = await RunAsync(username, "another@example.com");

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(FirstHubAdminOutcome.RoleGivenToExistingAccount));
            Assert.That(_context.Users.Users, Has.Count.EqualTo(1));
            Assert.That(user.RoleIn(App.HubCode), Is.EqualTo(AppRole.HubAdmin));
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Host"));
            Assert.That(user.Details.Password, Is.EqualTo("hashed:own-password"));
            Assert.That(user.Email, Is.EqualTo("ana@example.com"));
            Assert.That(
                _context.SecurityLog.Events,
                Is.EqualTo(new[] { $"RoleGiven:{user.Id}:hub:Admin:{SystemIdentity.Id}" }));
        });
    }

    [Test]
    public async Task ExistingAccountThatIsOff_IsRefused()
    {
        User user = _context.AddUser().TurnedOff();

        Result<FirstHubAdminOutcome> result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.TurnedOff));
            Assert.That(user.RoleIn(App.HubCode), Is.Null);
            Assert.That(user.IsActive, Is.False);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task AHubAdminExists_ChangesNothing()
    {
        User hubAdmin = _context.AddUser("ben");
        _context.GiveRole(hubAdmin, App.HubCode, AppRole.HubAdmin);
        User ana = _context.AddUser();

        Result<FirstHubAdminOutcome> result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Value, Is.EqualTo(FirstHubAdminOutcome.AlreadyExists));
            Assert.That(ana.RoleIn(App.HubCode), Is.Null);
            Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public async Task AnAdminOfAnotherApp_IsNotAHubAdmin()
    {
        _context.AddUser("ben", conferenceRole: "Admin");

        Result<FirstHubAdminOutcome> result = await RunAsync();

        Assert.That(result.Value, Is.EqualTo(FirstHubAdminOutcome.AccountCreated));
    }

    [Test]
    public async Task FailedSave_IsReturnedAndNotLoggedAsDone()
    {
        _context.UnitOfWork.FailWith = AuthErrors.EmailInUse;

        Result<FirstHubAdminOutcome> result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.EmailInUse));
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }

    [Test]
    public void WithoutTheHubsRole_SaysThatTheMigrationsAreMissing()
    {
        _context.Apps.Apps.Clear();

        Assert.That(async () => await RunAsync(), Throws.InvalidOperationException.With.Message.Contains("migrations"));
    }
}
