using System.Net;
using System.Text;
using Identity.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>
/// Only a hub admin gets past any of these addresses (FR-019). The caller who tries here is an Admin of Conference, the
/// highest role an app has, and every request is about their own account.
/// </summary>
public class HubAdminAccessTests : HubAdminEndpointsTestBase
{
    private const string NewAccount =
        """
        { "firstName": "Ben", "lastName": "Cruz", "email": "ben@example.com", "username": "ben",
          "password": "correct horse battery", "roles": { "hub": "Admin" } }
        """;

    private Guid _conferenceAdminId;

    private static readonly TestCaseData[] Addresses =
    [
        new("GET", "apps", null),
        new("GET", "accounts", null),
        new("POST", "accounts", NewAccount),
        new("PUT", "accounts/{id}/roles/hub", """{ "role": "Admin" }"""),
        new("DELETE", "accounts/{id}/roles/conference", null),
        new("PUT", "accounts/{id}/active", """{ "isActive": false }"""),
        new("POST", "accounts/{id}/reset-code", null),
    ];

    [SetUp]
    public async Task SetUpAsync() =>
        _conferenceAdminId = await Factory.SeedUserAsync("conference-admin", Password, ("conference", "Admin"));

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, string? body)
    {
        using HttpRequestMessage request =
            new(new HttpMethod(method), $"/api/identity/{path.Replace("{id}", _conferenceAdminId.ToString())}");
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request);
    }

    private async Task AssertNothingChangedAsync()
    {
        List<User> users = await Factory.ReadAsync(
            context => context.Users.AsNoTracking().Include(user => user.Roles).ToListAsync(CancellationToken.None));
        int codes = await Factory.ReadAsync(context => context.PasswordResetCodes.CountAsync(CancellationToken.None));

        User conferenceAdmin = users.Single(user => user.Id == _conferenceAdminId);
        Assert.Multiple(() =>
        {
            Assert.That(users, Has.Count.EqualTo(2));
            Assert.That(conferenceAdmin.IsActive, Is.True);
            Assert.That(conferenceAdmin.RoleIn("conference"), Is.EqualTo("Admin"));
            Assert.That(conferenceAdmin.RoleIn("hub"), Is.Null);
            Assert.That(codes, Is.Zero);
        });
    }

    [TestCaseSource(nameof(Addresses))]
    public async Task NotSignedIn_Returns401_AndChangesNothing(string method, string path, string? body)
    {
        using HttpResponseMessage response = await SendAsync(Anonymous, method, path, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        await AssertNothingChangedAsync();
    }

    [TestCaseSource(nameof(Addresses))]
    public async Task AnAdminOfConference_Gets403_AndChangesNothing(string method, string path, string? body)
    {
        HttpClient conferenceAdmin = await SignInAsync("conference-admin");

        using HttpResponseMessage response = await SendAsync(conferenceAdmin, method, path, body);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        await AssertNothingChangedAsync();
    }

    // Without this, a mistake in one of the requests above could be what stops it, instead of the rule.
    [TestCaseSource(nameof(Addresses))]
    public async Task AHubAdmin_SucceedsWithTheSameRequest(string method, string path, string? body)
    {
        using HttpResponseMessage response = await SendAsync(Boss, method, path, body);

        Assert.That(response.IsSuccessStatusCode, Is.True, await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task People_NotSignedIn_Returns401()
    {
        using HttpResponseMessage response = await Anonymous.GetAsync("/api/identity/apps/conference/people?role=Speaker");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
