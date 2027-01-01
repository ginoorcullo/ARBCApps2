using Identity.Application.Auth;
using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;

namespace Identity.IntegrationTests.Database;

/// <summary>Lookups ignore letter case and bring the roles along; the profile has no password data.</summary>
public class UserRepositoryTests : DatabaseTestBase
{
    private async Task<User> SaveUserAsync(string appCode = "conference", string roleName = "Host")
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "Ana", "stored-hash").Value;
        IdentityDbContext context = NewContext();
        await TestRoles.GiveAsync(context, user, appCode, roleName);
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    [TestCase("ANA@EXAMPLE.COM")]
    [TestCase("ana")]
    public async Task GetByLoginAsync_IgnoresCaseAndIncludesDetailsAndRoles(string login)
    {
        User saved = await SaveUserAsync();

        User? found = await new UserRepository(NewContext()).GetByLoginAsync(login, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found?.Id, Is.EqualTo(saved.Id));
            Assert.That(found?.Details.Password, Is.EqualTo("stored-hash"));
            Assert.That(found?.RoleIn("conference"), Is.EqualTo("Host"));
        });
    }

    [Test]
    public async Task EveryOtherLookup_AlsoIgnoresCaseAndIncludesDetailsAndRoles()
    {
        User saved = await SaveUserAsync();

        User?[] found =
        [
            await new UserRepository(NewContext()).GetByIdAsync(saved.Id, CancellationToken.None),
            await new UserRepository(NewContext()).GetByEmailAsync("ANA@example.com", CancellationToken.None),
            await new UserRepository(NewContext()).GetByUsernameAsync("ANA", CancellationToken.None),
        ];

        Assert.Multiple(() =>
        {
            Assert.That(found.Select(user => user?.Id), Is.All.EqualTo(saved.Id));
            Assert.That(found.Select(user => user?.Details.Password), Is.All.EqualTo("stored-hash"));
            Assert.That(found.Select(user => user?.RoleIn("conference")), Is.All.EqualTo("Host"));
        });
    }

    [Test]
    public async Task GetByUsernameAsync_DoesntFindAnEmail()
    {
        await SaveUserAsync();

        Assert.That(await new UserRepository(NewContext()).GetByUsernameAsync("ana@example.com", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task GetByLoginAsync_UnknownLogin_ReturnsNull()
    {
        await SaveUserAsync();

        Assert.That(await new UserRepository(NewContext()).GetByLoginAsync("nobody", CancellationToken.None), Is.Null);
    }

    [Test]
    public async Task AnyHubAdminAsync_FalseThenTrue()
    {
        Assert.That(await new UserRepository(NewContext()).AnyHubAdminAsync(CancellationToken.None), Is.False);

        await SaveUserAsync("hub", "Admin");

        Assert.That(await new UserRepository(NewContext()).AnyHubAdminAsync(CancellationToken.None), Is.True);
    }

    [Test]
    public async Task AnyHubAdminAsync_AnAdminOfAnotherAppDoesntCount()
    {
        await SaveUserAsync("conference", "Admin");

        Assert.That(await new UserRepository(NewContext()).AnyHubAdminAsync(CancellationToken.None), Is.False);
    }

    [Test]
    public async Task CountOtherActiveHubAdminsAsync_CountsOnlyOthersWhoCanStillDoIt()
    {
        User boss = await SaveUserAsync("hub", "Admin");
        IdentityDbContext context = NewContext();
        User second = User.Create("Ben", "Cruz", "ben@example.com", "ben", "hash").Value;
        User turnedOff = User.Create("Carla", "Diaz", "carla@example.com", "carla", "hash").Value;
        User conferenceAdmin = User.Create("Dan", "Evora", "dan@example.com", "dan", "hash").Value;
        await TestRoles.GiveAsync(context, second, "hub", "Admin");
        await TestRoles.GiveAsync(context, turnedOff, "hub", "Admin");
        await TestRoles.GiveAsync(context, conferenceAdmin, "conference", "Admin");
        turnedOff.TurnOff();
        context.Users.AddRange(second, turnedOff, conferenceAdmin);
        await context.SaveChangesAsync(CancellationToken.None);
        UserRepository repository = new(NewContext());

        int besideBoss = await repository.CountOtherActiveHubAdminsAsync(boss.Id, CancellationToken.None);
        int besideTurnedOff = await repository.CountOtherActiveHubAdminsAsync(turnedOff.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(besideBoss, Is.EqualTo(1));
            Assert.That(besideTurnedOff, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task EmailAndUsernameExistsAsync_IgnoreCase()
    {
        await SaveUserAsync();
        UserRepository repository = new(NewContext());

        bool emailOtherCase = await repository.EmailExistsAsync("ANA@example.com", CancellationToken.None);
        bool emailUnknown = await repository.EmailExistsAsync("ben@example.com", CancellationToken.None);
        bool usernameOtherCase = await repository.UsernameExistsAsync("ANA", CancellationToken.None);
        bool usernameUnknown = await repository.UsernameExistsAsync("ben", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(emailOtherCase, Is.True);
            Assert.That(emailUnknown, Is.False);
            Assert.That(usernameOtherCase, Is.True);
            Assert.That(usernameUnknown, Is.False);
        });
    }

    [Test]
    public async Task GetProfileAsync_ReturnsTheRoleInEachApp()
    {
        User saved = await SaveUserAsync();
        IdentityDbContext context = NewContext();
        User loaded = (await new UserRepository(context).GetByIdAsync(saved.Id, CancellationToken.None))!;
        await TestRoles.GiveAsync(context, loaded, "hub", "Admin");
        await context.SaveChangesAsync(CancellationToken.None);

        UserProfileDto? profile = await new AccountQueries(NewContext()).GetProfileAsync(saved.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(profile?.Id, Is.EqualTo(saved.Id));
            Assert.That(profile?.FirstName, Is.EqualTo("Ana"));
            Assert.That(profile?.LastName, Is.EqualTo("Reyes"));
            Assert.That(profile?.Email, Is.EqualTo("ana@example.com"));
            Assert.That(profile?.Username, Is.EqualTo("Ana"));
            Assert.That(
                profile?.Roles,
                Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host", ["hub"] = "Admin" }));
        });
    }

    [Test]
    public async Task GetProfileAsync_UnknownUser_ReturnsNull() =>
        Assert.That(await new AccountQueries(NewContext()).GetProfileAsync(Guid.CreateVersion7(), CancellationToken.None), Is.Null);
}
