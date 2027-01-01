using Identity.Application.People;
using Identity.Application.People.ListPeople;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.People;

/// <summary>People see who else is in their app, by name only, and nothing about other apps.</summary>
public class ListPeopleQueryHandlerTests
{
    private AuthTestContext _context = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp()
    {
        _context = new AuthTestContext();
        User caller = _context.AddUser("caller", conferenceRole: "Admin");
        _context.CurrentUser.SignIn(caller.Id, Guid.NewGuid());
        _context.CurrentUser.Roles["conference"] = "Admin";
    }

    private Task<Result<IReadOnlyList<PersonDto>>> ListAsync(string appCode, string role) =>
        new ListPeopleQueryHandler(_context.CurrentUser, _context.Apps, _context.AccountQueries)
            .Handle(new ListPeopleQuery(appCode, role), CancellationToken.None);

    [Test]
    public async Task ReturnsWhoHasThatRole_WithoutAccountsThatAreOff()
    {
        User ana = _context.AddUser(conferenceRole: "Speaker");
        _context.AddUser("turned-off", conferenceRole: "Speaker").TurnedOff();
        _context.AddUser("host", conferenceRole: "Host");

        Result<IReadOnlyList<PersonDto>> result = await ListAsync("conference", "Speaker");

        Assert.That(result.Value, Is.EqualTo(new[] { new PersonDto(ana.Id, "Ana", "Reyes") }));
    }

    [TestCase("hub", "Admin")]
    [TestCase("hymns", "Admin")]
    [TestCase("hymns", "Boss")]
    public async Task NoRoleInThatApp_IsRefused_WithoutSayingWhetherItExists(string appCode, string role)
    {
        Result<IReadOnlyList<PersonDto>> result = await ListAsync(appCode, role);

        Assert.That(result.Error, Is.EqualTo(AppErrors.NoAccess));
    }

    [Test]
    public async Task AHubAdminWithoutARoleInTheApp_IsRefusedToo()
    {
        _context.CurrentUser.Roles.Clear();
        _context.CurrentUser.Roles[App.HubCode] = AppRole.HubAdmin;

        Result<IReadOnlyList<PersonDto>> result = await ListAsync("conference", "Speaker");

        Assert.That(result.Error, Is.EqualTo(AppErrors.NoAccess));
    }

    [Test]
    public async Task ARoleTheAppDoesntHave_IsUnknown()
    {
        Result<IReadOnlyList<PersonDto>> result = await ListAsync("conference", "Boss");

        Assert.That(result.Error, Is.EqualTo(AccountErrors.UnknownRole));
    }
}
