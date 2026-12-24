using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.IntegrationTests.Api.Hubs;
using Conference.Domain.References;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// Every endpoint against every signed-in level, as in specs/015-cohost-speaker-access/contracts/access-api.md
/// (FR-012, FR-013, FR-018, SC-003, SC-005) and specs/016-speaker-presentation/contracts/presentations-api.md
/// (FR-003, FR-004, SC-005).
/// </summary>
/// <remarks>
/// Each level is a real account, stored in the database and signed in through the API, so the token is the one a
/// browser gets, and <c>/me</c> and change password can find the user. A Speaker can't be made through signup
/// (FR-016), so the accounts are stored directly.
/// <para>
/// "Allowed" means "past the policy": any answer but 401 or 403. Requests use an unknown id or a harmless body, so
/// nothing a later row depends on changes.
/// </para>
/// </remarks>
public class AccessMatrixTests
{
    private const string Password = "correct horse battery";
    private const int UnknownId = 999_999;

    private static readonly AccessId[] SignedInLevels = [AccessId.Admin, AccessId.Host, AccessId.CoHost, AccessId.Speaker];
    private static readonly AccessId[] Everyone = SignedInLevels;
    private static readonly AccessId[] PoolSifters = [AccessId.Admin, AccessId.Host, AccessId.CoHost];
    private static readonly AccessId[] QueueManagers = [AccessId.Admin, AccessId.Host];
    private static readonly AccessId[] AdminOnly = [AccessId.Admin];
    private static readonly AccessId[] Presenters = [AccessId.Admin, AccessId.Speaker];
    private static readonly Guid UnknownGuid = Guid.Parse("0f0e0d0c-0b0a-0908-0706-050403020100");

    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private readonly Dictionary<AccessId, string> _tokens = [];

    [OneTimeSetUp]
    public async Task OneTimeSetUpAsync()
    {
        _factory = new EndpointsApiFactory();
        await _factory.ResetDatabaseAsync();
        using HttpClient login = _factory.CreateClient();
        foreach (AccessId level in SignedInLevels)
        {
            string username = $"matrix-{level.ToString().ToLowerInvariant()}";
            await _factory.SeedUserAsync(username, Password, level);
            _tokens[level] = (await EndpointsApiFactory.LoginAsync(login, username, Password)).AccessToken;
        }
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    /// <summary>One row of the contract's matrix.</summary>
    /// <param name="Method">The HTTP method.</param>
    /// <param name="Path">The path.</param>
    /// <param name="Body">The JSON body, or null for none.</param>
    /// <param name="Allowed">The levels the policy lets through.</param>
    /// <param name="Anonymous">Whether signed-out callers are let through too.</param>
    public sealed record Row(string Method, string Path, object? Body, AccessId[] Allowed, bool Anonymous = false)
    {
        /// <inheritdoc />
        public override string ToString() => $"{Method} {Path}";
    }

    private static IEnumerable<TestCaseData> Rows()
    {
        Row[] rows =
        [
            new("POST", "/api/conference/questions", new { question = "Who may ask?" }, Everyone, Anonymous: true),
            new("GET", "/api/conference/questions", null, PoolSifters),
            new("GET", $"/api/conference/questions/{UnknownId}", null, PoolSifters),
            new("GET", "/api/conference/questions/queue", null, PoolSifters),
            new("POST", $"/api/conference/questions/{UnknownId}/queue", null, PoolSifters),
            new("POST", $"/api/conference/questions/{UnknownId}/reject", null, PoolSifters),
            new("POST", $"/api/conference/questions/{UnknownId}/done", null, QueueManagers),
            new("POST", $"/api/conference/questions/{UnknownId}/send-back", null, QueueManagers),
            new("PUT", "/api/conference/questions/queue/order", new { version = 0, questionIds = Array.Empty<int>() }, QueueManagers),
            new("GET", "/api/conference/display/switch", null, PoolSifters),
            new("PUT", "/api/conference/display/switch", new { isLive = false }, QueueManagers),
            new("GET", "/api/conference/display", null, AdminOnly),
            new("POST", "/api/conference/auth/signup", new { }, AdminOnly),
            new("GET", "/api/conference/auth/me", null, Everyone),
            new("POST", "/api/conference/auth/change-password", new { currentPassword = "not the password", newPassword = "another long password" }, Everyone),
            // Feature 016, contracts/presentations-api.md "Access matrix". Unknown ids and an invalid start keep the
            // shared in-memory store unchanged.
            new("GET", "/api/conference/presentations", null, Presenters),
            new("POST", "/api/conference/presentations/uploads", new { pageCount = 0 }, Presenters),
            new("PUT", $"/api/conference/presentations/uploads/{UnknownGuid}/pages/1", new { }, Presenters),
            new("POST", $"/api/conference/presentations/uploads/{UnknownGuid}/complete", null, Presenters),
            new("DELETE", $"/api/conference/presentations/uploads/{UnknownGuid}", null, Presenters),
            new("GET", $"/api/conference/presentations/{UnknownGuid}/pages/1", null, Presenters),
            new("DELETE", $"/api/conference/presentations/{UnknownGuid}", null, Presenters),
            new("GET", "/api/conference/presentations/screen", null, Presenters),
            new("PUT", "/api/conference/presentations/screen", new { presentationId = UnknownGuid, pageNumber = 1 }, Presenters),
            new("DELETE", "/api/conference/presentations/screen", null, Presenters),
            // Feature 017: the Speaker accounts, for an Admin's upload on their behalf.
            new("GET", "/api/conference/presentations/speakers", null, AdminOnly),
        ];

        foreach (Row row in rows)
        {
            foreach (AccessId level in SignedInLevels)
            {
                yield return new TestCaseData(row, (AccessId?)level).SetArgDisplayNames(row.ToString(), level.ToString());
            }

            yield return new TestCaseData(row, null).SetArgDisplayNames(row.ToString(), "signed out");
        }
    }

    [TestCaseSource(nameof(Rows))]
    public async Task Endpoint_AnswersByLevel(Row row, AccessId? level)
    {
        using HttpClient client = _factory.CreateClient();
        EndpointsApiFactory.UseToken(client, level is AccessId signedIn ? _tokens[signedIn] : null);
        using HttpRequestMessage request = new(new HttpMethod(row.Method), row.Path)
        {
            Content = row.Body is null ? null : JsonContent.Create(row.Body),
        };

        using HttpResponseMessage response = await client.SendAsync(request);

        string answer = $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}";
        if (level is null && !row.Anonymous)
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), answer);
        }
        else if (level is null || row.Allowed.Contains(level.Value))
        {
            Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.Unauthorized).And.Not.EqualTo(HttpStatusCode.Forbidden), answer);
        }
        else
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), answer);
        }
    }

    [TestCase(AccessId.Admin, "Admin")]
    [TestCase(AccessId.Host, "Host")]
    [TestCase(AccessId.CoHost, "CoHost")]
    [TestCase(AccessId.Speaker, "Speaker")]
    public async Task Me_ReportsTheLevel(AccessId level, string expected)
    {
        using HttpClient client = _factory.CreateClient();
        EndpointsApiFactory.UseToken(client, _tokens[level]);

        using HttpResponseMessage response = await client.GetAsync("/api/conference/auth/me");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(body.RootElement.GetProperty("accessLevel").GetString(), Is.EqualTo(expected));
    }

    [TestCase(AccessId.CoHost)]
    [TestCase(AccessId.Host)]
    [TestCase(AccessId.Admin)]
    public async Task Hub_ConnectsForPoolSifters(AccessId level)
    {
        await using HubTestClient client = HubTestClient.Create(_factory, _tokens[level]);

        await client.Connection.StartAsync();

        Assert.That(client.Connection.State, Is.EqualTo(HubConnectionState.Connected));
    }

    [Test]
    public async Task Hub_RefusesSpeaker()
    {
        await using HubTestClient client = HubTestClient.Create(_factory, _tokens[AccessId.Speaker]);

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("403"));
    }
}
