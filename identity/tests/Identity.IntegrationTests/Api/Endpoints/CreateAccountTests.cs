using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>User Story 3 end to end: a hub admin creates an account.</summary>
public class CreateAccountTests : HubAdminEndpointsTestBase
{
    private static object Ben(string email = "ben@example.com", string username = "ben", object? roles = null) => new
    {
        firstName = "Ben",
        lastName = "Cruz",
        email,
        username,
        password = Password,
        roles,
    };

    private Task<HttpResponseMessage> CreateAsync(object body) => Boss.PostAsJsonAsync("/api/identity/accounts", body);

    private Task<int> CountAccountsAsync() => Factory.ReadAsync(context => context.Users.CountAsync(CancellationToken.None));

    [Test]
    public async Task TheNewAccount_SignsInWithExactlyItsRoles()
    {
        using HttpResponseMessage response = await CreateAsync(Ben(roles: new { conference = "CoHost", hub = "Admin" }));
        using HttpResponseMessage login = await TryLoginAsync("ben");

        JsonElement account = await BodyAsync(response);
        Dictionary<string, string> tokenRoles = await TokenRolesAsync(login);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(account.GetProperty("id").GetGuid(), Is.Not.EqualTo(Guid.Empty));
            Assert.That(account.GetProperty("firstName").GetString(), Is.EqualTo("Ben"));
            Assert.That(account.GetProperty("lastName").GetString(), Is.EqualTo("Cruz"));
            Assert.That(account.GetProperty("email").GetString(), Is.EqualTo("ben@example.com"));
            Assert.That(account.GetProperty("username").GetString(), Is.EqualTo("ben"));
            Assert.That(account.GetProperty("isActive").GetBoolean(), Is.True);
            Assert.That(
                RolesOf(account),
                Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "CoHost", ["hub"] = "Admin" }));
            Assert.That(
                tokenRoles,
                Is.EquivalentTo(new Dictionary<string, string> { ["role.conference"] = "CoHost", ["role.hub"] = "Admin" }));
        });
    }

    [Test]
    public async Task WithoutRoles_TheAccountSignsIn_AndHasNone()
    {
        using HttpResponseMessage response = await CreateAsync(Ben());
        using HttpResponseMessage login = await TryLoginAsync("ben");

        Dictionary<string, string> tokenRoles = await TokenRolesAsync(login);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(tokenRoles, Is.Empty);
        });
    }

    [TestCase("BOSS@example.com", "ben", "Auth.EmailInUse")]
    [TestCase("ben@example.com", "Boss", "Auth.UsernameTaken")]
    public async Task TakenEmailOrUsername_InAnotherCase_Returns409AndSaysWhichOne(string email, string username, string code)
    {
        using HttpResponseMessage response = await CreateAsync(Ben(email, username));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, code);
        Assert.That(await CountAccountsAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task TheSameUsername_CreatedAtTheSameMoment_Returns409()
    {
        BeforeNextSave = async () =>
        {
            using HttpResponseMessage other = await CreateAsync(Ben(email: "other@example.com"));
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        };

        using HttpResponseMessage response = await CreateAsync(Ben());

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Auth.UsernameTaken");
        Assert.That(await CountAccountsAsync(), Is.EqualTo(2));
    }

    [TestCase("hymns", "Admin")]
    [TestCase("conference", "Boss")]
    [TestCase("conference", null)]
    public async Task UnknownAppOrRole_Returns400_AndCreatesNothing(string app, string? role)
    {
        using HttpResponseMessage response = await CreateAsync(Ben(roles: new Dictionary<string, string?> { [app] = role }));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Accounts.UnknownRole");
        Assert.That(await CountAccountsAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task NothingFilledIn_Returns400ListingEveryField()
    {
        using HttpResponseMessage response = await CreateAsync(new { });

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        string[] fields = (await BodyAsync(response)).GetProperty("errors").EnumerateObject().Select(field => field.Name).ToArray();
        Assert.That(fields, Is.EquivalentTo(new[] { "firstName", "lastName", "email", "username", "password" }));
    }
}
