using Identity.Application.Accounts;
using Identity.Application.Accounts.CreateAccount;
using Identity.Domain.Accounts;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Accounts;

/// <summary>A hub admin creates an account with exactly the roles they chose.</summary>
public class CreateAccountCommandHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.
    private User _hubAdmin = null!;

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        _hubAdmin = _context.SignInHubAdmin();
    }

    private Task<Result<AccountDto>> CreateAsync(
        string email = "ben@example.com",
        string username = "ben",
        string firstName = "Ben",
        params (string AppCode, string RoleName)[] roles) =>
        new CreateAccountCommandHandler(
                _context.Users,
                _context.Apps,
                _context.Hasher,
                _context.UnitOfWork,
                _context.CurrentUser,
                _context.SecurityLog)
            .Handle(
                new CreateAccountCommand(
                    firstName,
                    "Cruz",
                    email,
                    username,
                    "first-password",
                    roles.ToDictionary(role => role.AppCode, role => role.RoleName)),
                CancellationToken.None);

    private void AssertNothingHappened()
    {
        Assert.That(_context.Users.Users, Is.EqualTo(new[] { _hubAdmin }));
        Assert.That(_context.UnitOfWork.SaveCount, Is.Zero);
        Assert.That(_context.SecurityLog.Events, Is.Empty);
    }

    [Test]
    public async Task CreatesTheAccount_WithAHashedPasswordAndExactlyThoseRoles()
    {
        Result<AccountDto> result = await CreateAsync(roles: [("conference", "CoHost"), ("hub", "Admin")]);

        User ben = _context.Users.Users.Single(user => user.Username == "ben");
        Assert.Multiple(() =>
        {
            Assert.That(ben.Details.Password, Is.EqualTo("hashed:first-password"));
            Assert.That(ben.Roles, Has.Count.EqualTo(2));
            Assert.That(ben.RoleIn("conference"), Is.EqualTo("CoHost"));
            Assert.That(ben.IsHubAdmin, Is.True);
            Assert.That(_context.UnitOfWork.SaveCount, Is.EqualTo(1));

            Assert.That(result.Value.Id, Is.EqualTo(ben.Id));
            Assert.That(result.Value.FirstName, Is.EqualTo("Ben"));
            Assert.That(result.Value.LastName, Is.EqualTo("Cruz"));
            Assert.That(result.Value.Email, Is.EqualTo("ben@example.com"));
            Assert.That(result.Value.Username, Is.EqualTo("ben"));
            Assert.That(result.Value.IsActive, Is.True);
            Assert.That(
                result.Value.Roles,
                Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "CoHost", ["hub"] = "Admin" }));
        });
    }

    [Test]
    public async Task WithoutRoles_TheAccountCanOpenNoApp()
    {
        Result<AccountDto> result = await CreateAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.Roles, Is.Empty);
        });
    }

    [Test]
    public async Task RecordsTheAccountAndEachRole_WithWhoDidIt()
    {
        Result<AccountDto> result = await CreateAsync(roles: [("conference", "Host"), ("hub", "Admin")]);

        Guid id = result.Value.Id;
        Assert.That(
            _context.SecurityLog.Events,
            Is.EqualTo(new[]
            {
                $"AccountCreated:{id}:{_hubAdmin.Id}",
                $"RoleGiven:{id}:conference:Host:{_hubAdmin.Id}",
                $"RoleGiven:{id}:hub:Admin:{_hubAdmin.Id}",
            }));
    }

    [TestCase("hymns", "Admin")]
    [TestCase("conference", "Boss")]
    [TestCase("conference", "host")]
    [TestCase("conference", "")]
    [TestCase("hub", "Host")]
    public async Task UnknownAppOrRole_IsRefused_AlsoNextToAGoodOne(string appCode, string roleName)
    {
        // The good role is in the other app, because one app can't be in the map twice.
        (string, string) good = appCode == "conference" ? ("hub", "Admin") : ("conference", "Host");

        Result<AccountDto> result = await CreateAsync(roles: [good, (appCode, roleName)]);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.UnknownRole));
            AssertNothingHappened();
        });
    }

    [Test]
    public async Task EmailOfSomeoneElse_InAnotherCase_IsEmailInUse()
    {
        Result<AccountDto> result = await CreateAsync(email: " BOSS@Example.com ");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.EmailInUse));
            AssertNothingHappened();
        });
    }

    [Test]
    public async Task UsernameOfSomeoneElse_InAnotherCase_IsUsernameTaken()
    {
        Result<AccountDto> result = await CreateAsync(username: " BOSS ");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.UsernameTaken));
            AssertNothingHappened();
        });
    }

    [Test]
    public async Task ARuleOfTheAccountItself_IsReturned()
    {
        Result<AccountDto> result = await CreateAsync(firstName: " ");

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(UserErrors.FirstNameRequired));
            AssertNothingHappened();
        });
    }

    [Test]
    public async Task TakenByAnotherRequestAtTheSameMoment_IsReturnedAndNotLoggedAsDone()
    {
        _context.UnitOfWork.FailWith = AuthErrors.UsernameTaken;

        Result<AccountDto> result = await CreateAsync(roles: [("conference", "Host")]);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AuthErrors.UsernameTaken));
            Assert.That(_context.SecurityLog.Events, Is.Empty);
        });
    }
}
