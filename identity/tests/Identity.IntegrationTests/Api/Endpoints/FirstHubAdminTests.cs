using Identity.Api.Commands;
using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>End to end: the <c>first-hub-admin</c> command, and then signing in with that account.</summary>
public class FirstHubAdminTests
{
    private const string Password = "correct horse battery";
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.

    [OneTimeSetUp]
    public void OneTimeSetUp() => _factory = new EndpointsApiFactory();

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [SetUp]
    public Task SetUpAsync() => _factory.ResetDatabaseAsync();

    private async Task<(int ExitCode, string Output, string Error)> RunAsync(params (string Key, string Value)[] settings)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(
                setting => $"BootstrapAdmin:{setting.Key}", setting => (string?)setting.Value))
            .Build();
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = await FirstHubAdminCommandRunner.RunAsync(
            _factory.Services, configuration, output, error, CancellationToken.None);
        return (exitCode, output.ToString(), error.ToString());
    }

    private static readonly (string Key, string Value)[] NewAccount =
    [
        ("Username", "boss"), ("FirstName", "Bea"), ("LastName", "Santos"), ("Email", "bea@example.com"), ("Password", Password),
    ];

    private Task<List<User>> UsersAsync() =>
        _factory.ReadAsync(context => context.Users.Include(u => u.Roles).AsNoTracking().ToListAsync(CancellationToken.None));

    [Test]
    public async Task NewAccount_CanSignIn_AndRunningItAgainChangesNothing()
    {
        (int exitCode, string output, string error) = await RunAsync(NewAccount);
        (int secondExitCode, string secondOutput, _) = await RunAsync(("Username", "someone-else"));

        using HttpClient client = _factory.CreateClient();
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(client, "boss", Password);
        List<User> users = await UsersAsync();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error);
            Assert.That(output, Does.Contain("first hub admin"));
            Assert.That(output + error, Does.Not.Contain(Password));
            Assert.That(tokens.AccessToken, Is.Not.Empty);
            Assert.That(users.Single().RoleIn("hub"), Is.EqualTo("Admin"));
            Assert.That(secondExitCode, Is.Zero);
            Assert.That(secondOutput, Does.Contain("Nothing changed"));
        });
    }

    [Test]
    public async Task ExistingAccount_NeedsOnlyItsUsername_AndKeepsItsPassword()
    {
        await _factory.SeedUserAsync("ana", Password, ("conference", "Host"));

        (int exitCode, _, string error) = await RunAsync(("Username", "ANA"));

        using HttpClient client = _factory.CreateClient();
        await EndpointsApiFactory.LoginAsync(client, "ana", Password);
        User user = (await UsersAsync()).Single();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero, error);
            Assert.That(user.RoleIn("hub"), Is.EqualTo("Admin"));
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Host"));
        });
    }

    [Test]
    public async Task ExistingAccountThatIsOff_IsRefused()
    {
        Guid id = await _factory.SeedUserAsync("ana", Password);
        await _factory.TurnOffAsync(id);

        (int exitCode, _, string error) = await RunAsync(("Username", "ana"));

        User user = (await UsersAsync()).Single();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(error, Does.Contain("Accounts.TurnedOff"));
            Assert.That(user.Roles, Is.Empty);
        });
    }

    [Test]
    public async Task MissingSettings_AreAllNamed_AndNothingIsCreated()
    {
        (int exitCode, _, string error) = await RunAsync(("Username", "boss"), ("Password", "short"));

        List<User> users = await UsersAsync();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(error, Does.Contain("BootstrapAdmin:FirstName").IgnoreCase);
            Assert.That(error, Does.Contain("BootstrapAdmin:LastName").IgnoreCase);
            Assert.That(error, Does.Contain("BootstrapAdmin:Email").IgnoreCase);
            Assert.That(error, Does.Contain("BootstrapAdmin:Password").IgnoreCase);
            Assert.That(error, Does.Not.Contain("BootstrapAdmin:Username").IgnoreCase);
            Assert.That(users, Is.Empty);
        });
    }
}
