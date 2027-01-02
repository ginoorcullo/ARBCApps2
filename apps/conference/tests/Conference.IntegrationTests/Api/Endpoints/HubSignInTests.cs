using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// Which access tokens Conference lets in, and that only the role in Conference counts. What each role may do is in
/// <see cref="AccessMatrixTests"/>.
/// </summary>
public class HubSignInTests
{
    private const string Pool = "/api/conference/questions";
    private const string Switch = "/api/conference/display/switch";
    private const string AdminsOnly = "/api/conference/display";

    private EndpointsApiFactory _factory = null!; // Assigned in SetUp before each test.

    [SetUp]
    public async Task SetUpAsync()
    {
        // A new API per test, so the requests to identity are this test's own.
        _factory = new EndpointsApiFactory();
        await _factory.ResetDatabaseAsync();
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    private HttpClient Client(string? token)
    {
        HttpClient client = _factory.CreateClient();
        EndpointsApiFactory.UseToken(client, token);
        return client;
    }

    private async Task<HttpStatusCode> StatusAsync(string path, string? token)
    {
        using HttpClient client = Client(token);
        using HttpResponseMessage response = await client.GetAsync(path);
        return response.StatusCode;
    }

    // ---------- not signed in: 401 ----------

    [Test]
    public async Task NoToken_Is401()
    {
        Assert.That(await StatusAsync(Pool, null), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ExpiredToken_Is401()
    {
        string token = TestHubTokens.Issue("Admin", validFor: TimeSpan.FromMinutes(-1));

        Assert.That(await StatusAsync(Pool, token), Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task AlteredToken_Is401()
    {
        // A Speaker makes themselves Admin, and keeps the signature.
        string token = TestHubTokens.Issue(AccessId.Speaker);
        string[] parts = token.Split('.');
        string payload = Base64UrlEncoder.Decode(parts[1]);
        string changed = payload.Replace("\"Speaker\"", "\"Admin\"", StringComparison.Ordinal);
        Assert.That(changed, Is.Not.EqualTo(payload));

        HttpStatusCode status = await StatusAsync(Pool, $"{parts[0]}.{Base64UrlEncoder.Encode(changed)}.{parts[2]}");

        Assert.That(status, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task TokenSignedWithAForeignKey_Is401()
    {
        using RSA foreign = RSA.Create(2048);

        HttpStatusCode status = await StatusAsync(Pool, TestHubTokens.Issue("Admin", key: foreign));

        Assert.That(status, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task TokenFromAnotherHub_Is401()
    {
        // For example from the testing services, used in production.
        HttpStatusCode status = await StatusAsync(Pool, TestHubTokens.Issue("Admin", issuer: "arbc-hub-elsewhere"));

        Assert.That(status, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // ---------- signed in, but not allowed here: 403 ----------

    [Test]
    public async Task NoRoleInConference_Is403()
    {
        Assert.That(await StatusAsync(Pool, TestHubTokens.Issue(role: null)), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task HubAdminWithoutARoleInConference_Is403()
    {
        string token = TestHubTokens.Issue(role: null, otherApp: ("hub", "Admin"));

        Assert.That(await StatusAsync(Pool, token), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [TestCase("Deacon")]
    [TestCase("admin")]
    [TestCase("1")]
    public async Task RoleThatConferenceDoesntKnow_Is403(string role)
    {
        Assert.That(await StatusAsync(Pool, TestHubTokens.Issue(role)), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task HostHereAndAdminElsewhere_HasOnlyAHostsRights()
    {
        string token = TestHubTokens.Issue("Host", otherApp: ("hymns", "Admin"));
        using HttpClient client = Client(token);

        using HttpResponseMessage asHost = await client.PutAsJsonAsync(Switch, new { isLive = false });

        Assert.That(asHost.StatusCode, Is.EqualTo(HttpStatusCode.OK), await asHost.Content.ReadAsStringAsync());
        Assert.That(await StatusAsync(AdminsOnly, token), Is.EqualTo(HttpStatusCode.Forbidden));
    }

    // ---------- what the token is used for ----------

    [Test]
    public async Task Guest_AsksWithoutAToken()
    {
        using HttpClient guest = Client(null);

        using HttpResponseMessage response = await guest.PostAsJsonAsync(Pool, new { question = "May I ask?" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task AChange_IsRecordedUnderTheAccountInTheToken()
    {
        Guid hostId = Guid.NewGuid();
        using HttpClient guest = Client(null);
        using HttpClient host = Client(TestHubTokens.Issue(AccessId.Host, hostId));
        int id = await SubmitAsync(guest, "Who changed me?");

        using HttpResponseMessage rejected = await host.PostAsync($"{Pool}/{id}/reject", null);

        Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.OK), await rejected.Content.ReadAsStringAsync());
        using IServiceScope scope = _factory.Services.CreateScope();
        ConferenceDbContext context = scope.ServiceProvider.GetRequiredService<ConferenceDbContext>();
        QuestionPool stored = await context.Questions.AsNoTracking().SingleAsync(question => question.Id == id, CancellationToken.None);
        Assert.That(stored.UpdatedBy, Is.EqualTo(hostId));
    }

    [Test]
    public async Task SignedInWork_NeverAsksIdentity()
    {
        // Identity is out of reach in this host, as when it is stopped.
        using HttpClient host = Client(TestHubTokens.Issue(AccessId.Host));
        int id = await SubmitAsync(host, "Does it still work?");

        using HttpResponseMessage queued = await host.PostAsync($"{Pool}/{id}/queue", null);
        using HttpResponseMessage shown = await host.PutAsJsonAsync(Switch, new { isLive = true });
        HttpStatusCode display = await StatusAsync(AdminsOnly, TestHubTokens.Issue(AccessId.Admin));

        Assert.Multiple(() =>
        {
            Assert.That(queued.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(shown.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(display, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(_factory.Identity.Requests, Is.Empty);
        });
    }

    private static async Task<int> SubmitAsync(HttpClient client, string question)
    {
        using HttpResponseMessage response = await client.PostAsJsonAsync(Pool, new { question });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetInt32();
    }
}
