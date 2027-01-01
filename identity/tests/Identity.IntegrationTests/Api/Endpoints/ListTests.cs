using System.Net;
using System.Text.Json;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>The three lists: accounts and apps for a hub admin, and the people in an app for that app. The order is tested in <see cref="Database.AccountQueriesTests"/>.</summary>
public class ListTests : HubAdminEndpointsTestBase
{
    private Guid _anaId;
    private Guid _benId;

    [SetUp]
    public async Task SetUpAsync()
    {
        _anaId = await Factory.SeedUserAsync("ana", Password, ("conference", "Speaker"));
        _benId = await Factory.SeedUserAsync("ben", Password, ("conference", "Speaker"));
        await Factory.TurnOffAsync(_benId);
    }

    private static string[] FieldsOf(JsonElement element) => element.EnumerateObject().Select(field => field.Name).ToArray();

    private static async Task<JsonElement[]> ItemsAsync(HttpResponseMessage response)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return (await BodyAsync(response)).EnumerateArray().ToArray();
    }

    [Test]
    public async Task Accounts_HasEveryone_AlsoWhoIsOff()
    {
        using HttpResponseMessage response = await Boss.GetAsync("/api/identity/accounts");

        JsonElement[] accounts = await ItemsAsync(response);
        JsonElement ben = accounts.Single(account => account.GetProperty("id").GetGuid() == _benId);
        Assert.Multiple(() =>
        {
            Assert.That(accounts.Select(account => account.GetProperty("id").GetGuid()), Is.EquivalentTo(new[] { BossId, _anaId, _benId }));
            Assert.That(
                FieldsOf(ben),
                Is.EquivalentTo(new[] { "id", "firstName", "lastName", "email", "username", "roles", "isActive" }));
            Assert.That(ben.GetProperty("isActive").GetBoolean(), Is.False);
            Assert.That(RolesOf(ben), Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Speaker" }));
        });
    }

    [Test]
    public async Task Accounts_NeverReadsThePasswordTable()
    {
        Log.Messages.Clear(); // Adding the accounts of this test did write to that table.

        using HttpResponseMessage response = await Boss.GetAsync("/api/identity/accounts");

        Assert.Multiple(() =>
        {
            Assert.That(Log.Messages, Has.Some.Contains("\"User\""), "The SQL must be in the log, or the next check proves nothing.");
            Assert.That(Log.Messages, Has.None.Contains("UserDetails"));
        });
    }

    [Test]
    public async Task Apps_HasTheRolesThatCanBeGiven()
    {
        using HttpResponseMessage response = await Boss.GetAsync("/api/identity/apps");

        JsonElement[] apps = await ItemsAsync(response);
        JsonElement conference = apps.Single(app => app.GetProperty("code").GetString() == "conference");
        JsonElement coHost = conference.GetProperty("roles").EnumerateArray().Single(role => role.GetProperty("name").GetString() == "CoHost");
        Assert.Multiple(() =>
        {
            Assert.That(apps.Select(app => app.GetProperty("code").GetString()), Is.EquivalentTo(new[] { "hub", "conference" }));
            Assert.That(FieldsOf(conference), Is.EquivalentTo(new[] { "code", "name", "roles" }));
            Assert.That(conference.GetProperty("name").GetString(), Is.EqualTo("Conference Ask Us"));
            Assert.That(FieldsOf(coHost), Is.EquivalentTo(new[] { "name", "displayName" }));
        });
    }

    [Test]
    public async Task People_ForSomeoneInThatApp_HasNamesOnly_WithoutWhoIsOff()
    {
        await Factory.SeedUserAsync("host", Password, ("conference", "Host"));
        HttpClient host = await SignInAsync("host");

        using HttpResponseMessage response = await host.GetAsync("/api/identity/apps/conference/people?role=Speaker");

        JsonElement[] people = await ItemsAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(people.Select(person => person.GetProperty("id").GetGuid()), Is.EqualTo(new[] { _anaId }));
            Assert.That(FieldsOf(people[0]), Is.EquivalentTo(new[] { "id", "firstName", "lastName" }));
        });
    }

    [TestCase("conference")]
    [TestCase("hymns")]
    public async Task People_ForAHubAdminWithoutARoleInThatApp_Returns403(string app)
    {
        using HttpResponseMessage response = await Boss.GetAsync($"/api/identity/apps/{app}/people?role=Speaker");

        await AssertProblemAsync(response, HttpStatusCode.Forbidden, "Apps.NoAccess");
    }

    [TestCase("?role=Boss", "Accounts.UnknownRole")]
    [TestCase("?role=", "Validation.Failed")]
    [TestCase("", "Validation.Failed")]
    public async Task People_UnknownOrMissingRole_Returns400(string query, string code)
    {
        HttpClient ana = await SignInAsync("ana");

        using HttpResponseMessage response = await ana.GetAsync($"/api/identity/apps/conference/people{query}");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
    }
}
