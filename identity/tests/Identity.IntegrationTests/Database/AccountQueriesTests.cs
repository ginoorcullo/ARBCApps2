using Identity.Application.Accounts;
using Identity.Application.People;
using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;

namespace Identity.IntegrationTests.Database;

/// <summary>Lists of people are sorted by last then first name, the way a person would sort them.</summary>
public class AccountQueriesTests : DatabaseTestBase
{
    private async Task<User> SaveUserAsync(
        string firstName, string lastName, bool isActive = true, params (string AppCode, string RoleName)[] roles)
    {
        string username = $"{firstName}.{lastName}".Replace(" ", "");
        User user = User.Create(firstName, lastName, $"{username}@example.com", username, "stored-hash").Value;
        IdentityDbContext context = NewContext();
        foreach ((string appCode, string roleName) in roles)
        {
            await TestRoles.GiveAsync(context, user, appCode, roleName);
        }

        if (!isActive)
        {
            user.TurnOff();
        }

        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    [Test]
    public async Task ListAccountsAsync_SortsByLastThenFirstName_WithoutLookingAtCapitals()
    {
        await SaveUserAsync("Ana", "Zamora");
        await SaveUserAsync("maria", "Cruz");
        await SaveUserAsync("Ben", "de la Cruz");
        await SaveUserAsync("Zoe", "Cruz");
        await SaveUserAsync("Carla", "Abad");
        await SaveUserAsync("Ben", "Cruz");

        IReadOnlyList<AccountDto> accounts = await new AccountQueries(NewContext()).ListAccountsAsync(CancellationToken.None);

        Assert.That(
            accounts.Select(account => $"{account.FirstName} {account.LastName}"),
            Is.EqualTo(new[] { "Carla Abad", "Ben Cruz", "maria Cruz", "Zoe Cruz", "Ben de la Cruz", "Ana Zamora" }));
    }

    [Test]
    public async Task ListAccountsAsync_HasEveryField_AlsoOfAnAccountThatIsOff()
    {
        User ana = await SaveUserAsync("Ana", "Reyes", isActive: false, ("conference", "Host"), ("hub", "Admin"));

        IReadOnlyList<AccountDto> accounts = await new AccountQueries(NewContext()).ListAccountsAsync(CancellationToken.None);

        AccountDto account = accounts.Single();
        Assert.Multiple(() =>
        {
            Assert.That(account.Id, Is.EqualTo(ana.Id));
            Assert.That(account.FirstName, Is.EqualTo("Ana"));
            Assert.That(account.LastName, Is.EqualTo("Reyes"));
            Assert.That(account.Email, Is.EqualTo("Ana.Reyes@example.com"));
            Assert.That(account.Username, Is.EqualTo("Ana.Reyes"));
            Assert.That(account.IsActive, Is.False);
            Assert.That(
                account.Roles,
                Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host", ["hub"] = "Admin" }));
        });
    }

    [Test]
    public async Task ListPeopleAsync_HasOnlyThatRoleInThatApp_SortedAndWithoutWhoIsOff()
    {
        User zamora = await SaveUserAsync("Ana", "Zamora", isActive: true, ("conference", "Admin"));
        User delaCruz = await SaveUserAsync("Ben", "de la Cruz", isActive: true, ("conference", "Admin"), ("hub", "Admin"));
        await SaveUserAsync("Carla", "Abad", isActive: false, ("conference", "Admin"));
        await SaveUserAsync("Dan", "Evora", isActive: true, ("conference", "Host"));
        await SaveUserAsync("Eva", "Flores", isActive: true, ("hub", "Admin"));

        IReadOnlyList<PersonDto> people =
            await new AccountQueries(NewContext()).ListPeopleAsync("conference", "Admin", CancellationToken.None);

        Assert.That(
            people,
            Is.EqualTo(new[] { new PersonDto(delaCruz.Id, "Ben", "de la Cruz"), new PersonDto(zamora.Id, "Ana", "Zamora") }));
    }
}
