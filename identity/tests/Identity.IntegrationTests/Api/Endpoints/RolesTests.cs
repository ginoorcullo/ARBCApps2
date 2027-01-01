using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>User Story 3 end to end: a hub admin gives, changes and takes away roles.</summary>
public class RolesTests : HubAdminEndpointsTestBase
{
    private Guid _anaId;

    [SetUp]
    public async Task SetUpAsync() => _anaId = await Factory.SeedUserAsync("ana", Password, ("conference", "Host"));

    private async Task<Dictionary<string, string>> StoredRolesAsync(string username)
    {
        using HttpResponseMessage login = await TryLoginAsync(username);
        return await TokenRolesAsync(login);
    }

    [Test]
    public async Task AChangedRole_IsInTheNextRenewal()
    {
        TestTokens session = await EndpointsApiFactory.LoginAsync(Anonymous, "ana", Password);

        using HttpResponseMessage response = await GiveRoleAsync(_anaId, "conference", "Speaker");
        using HttpResponseMessage renewal = await RenewAsync(session.RefreshToken);

        JsonElement account = await BodyAsync(response);
        Dictionary<string, string> tokenRoles = await TokenRolesAsync(renewal);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(account.GetProperty("id").GetGuid(), Is.EqualTo(_anaId));
            Assert.That(RolesOf(account), Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Speaker" }));
            Assert.That(tokenRoles, Is.EquivalentTo(new Dictionary<string, string> { ["role.conference"] = "Speaker" }));
        });
    }

    [Test]
    public async Task ARoleInAnotherApp_IsAddedNextToTheFirst()
    {
        using HttpResponseMessage response = await GiveRoleAsync(_anaId, "hub", "Admin");

        Assert.That(
            RolesOf(await BodyAsync(response)),
            Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host", ["hub"] = "Admin" }));
    }

    [Test]
    public async Task ARemovedRole_IsGoneInTheNextRenewal_AndRemovingItAgainSucceeds()
    {
        TestTokens session = await EndpointsApiFactory.LoginAsync(Anonymous, "ana", Password);

        using HttpResponseMessage response = await RemoveRoleAsync(_anaId, "conference");
        using HttpResponseMessage again = await RemoveRoleAsync(_anaId, "conference");
        using HttpResponseMessage renewal = await RenewAsync(session.RefreshToken);

        JsonElement account = await BodyAsync(response);
        Dictionary<string, string> tokenRoles = await TokenRolesAsync(renewal);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(RolesOf(account), Is.Empty);
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tokenRoles, Is.Empty);
        });
    }

    [Test]
    public async Task UnknownAccount_Returns404()
    {
        using HttpResponseMessage give = await GiveRoleAsync(Guid.NewGuid(), "conference", "Host");
        using HttpResponseMessage remove = await RemoveRoleAsync(Guid.NewGuid(), "conference");

        await AssertProblemAsync(give, HttpStatusCode.NotFound, "Accounts.NotFound");
        await AssertProblemAsync(remove, HttpStatusCode.NotFound, "Accounts.NotFound");
    }

    [TestCase("hymns", "Admin", "Accounts.UnknownRole")]
    [TestCase("conference", "Boss", "Accounts.UnknownRole")]
    [TestCase("conference", null, "Validation.Failed")]
    public async Task UnknownOrMissingRole_Returns400_AndKeepsTheRole(string app, string? role, string code)
    {
        using HttpResponseMessage response = await GiveRoleAsync(_anaId, app, role);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
        Assert.That(
            await StoredRolesAsync("ana"), Is.EquivalentTo(new Dictionary<string, string> { ["role.conference"] = "Host" }));
    }

    [Test]
    public async Task TheLastHubAdmin_CantRemoveThemselves_UntilSomeoneElseIsOne()
    {
        using HttpResponseMessage refused = await RemoveRoleAsync(BossId, "hub");
        await AssertProblemAsync(refused, HttpStatusCode.Conflict, "Accounts.LastHubAdmin");
        Assert.That(await StoredRolesAsync("boss"), Is.EquivalentTo(new Dictionary<string, string> { ["role.hub"] = "Admin" }));

        using HttpResponseMessage second = await GiveRoleAsync(_anaId, "hub", "Admin");
        using HttpResponseMessage allowed = await RemoveRoleAsync(BossId, "hub");

        Assert.Multiple(() =>
        {
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task TwoHubAdminsRemoveEachOther_AtTheSameMoment_OneStays()
    {
        Guid secondId = await Factory.SeedUserAsync("second", Password, ("hub", "Admin"));
        HttpClient second = await SignInAsync("second");
        BeforeNextSave = async () =>
        {
            using HttpResponseMessage first = await second.DeleteAsync($"/api/identity/accounts/{BossId}/roles/hub");
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        };

        using HttpResponseMessage response = await RemoveRoleAsync(secondId, "hub");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Accounts.ChangedByOthers");
        Dictionary<string, string> bossRoles = await StoredRolesAsync("boss");
        Dictionary<string, string> secondRoles = await StoredRolesAsync("second");
        Assert.Multiple(() =>
        {
            Assert.That(bossRoles, Is.Empty);
            Assert.That(secondRoles, Is.EquivalentTo(new Dictionary<string, string> { ["role.hub"] = "Admin" }));
        });
    }

    // Changing a role, removing one and giving a first one are an UPDATE, a DELETE and an INSERT, and each of them notices the
    // other change in its own way.
    [TestCase("Host", "Speaker")]
    [TestCase("Host", null)]
    [TestCase(null, "Speaker")]
    public async Task TheSamePersonsRole_ChangedAtTheSameMoment_KeepsTheFirstChange(string? before, string? wanted)
    {
        Guid benId = before is null
            ? await Factory.SeedUserAsync("ben", Password)
            : await Factory.SeedUserAsync("ben", Password, ("conference", before));
        BeforeNextSave = async () =>
        {
            using HttpResponseMessage first = await GiveRoleAsync(benId, "conference", "CoHost");
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        };

        using HttpResponseMessage response = wanted is null
            ? await RemoveRoleAsync(benId, "conference")
            : await GiveRoleAsync(benId, "conference", wanted);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Accounts.ChangedByOthers");
        Assert.That(
            await StoredRolesAsync("ben"), Is.EquivalentTo(new Dictionary<string, string> { ["role.conference"] = "CoHost" }));
    }

    [Test]
    public async Task AnIdThatIsNotAnId_Returns404()
    {
        using HttpResponseMessage response =
            await Boss.PutAsJsonAsync("/api/identity/accounts/ana/roles/conference", new { role = "Host" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
