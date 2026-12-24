using System.Net;
using System.Text.Json;
using Conference.Api.Hubs;
using Conference.Application.Abstractions;
using Conference.Application.Questions;
using Conference.Domain.References;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api.Hubs;

/// <summary>
/// The questions hub without a database (feature 014, contracts/questions-hub.md, research R13): who may connect,
/// which origins, where a query-string token counts, and which screens receive which signal.
/// </summary>
[TestFixture]
public sealed class QuestionsHubTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    // Long enough for a signal that would arrive to have arrived; the hub runs in-process.
    private static readonly TimeSpan Silence = TimeSpan.FromMilliseconds(500);

    private ApiFactory factory = null!; // set in SetUp, before every test

    [SetUp]
    public void SetUp() => factory = new ApiFactory();

    [TearDown]
    public void TearDown() => factory.Dispose();

    [Test]
    public async Task NoToken_IsRefused()
    {
        // The clients depend on this address (specs/001-move-to-hub, contracts/http-api.md).
        Assert.That(LiveUpdatesSetup.HubPath, Is.EqualTo("/hubs/conference/questions"));

        await using HubTestClient client = HubTestClient.Create(factory, accessToken: null);

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("401"));
    }

    // A Speaker never gets question signals: they have their own hub (feature 015 FR-018, feature 016 FR-003).
    [TestCase(AccessId.Guest)]
    [TestCase(AccessId.Speaker)]
    public async Task NonSifterToken_IsForbidden(AccessId accessId)
    {
        string token = HubTestClient.IssueToken(factory, accessId);
        await using HubTestClient client = HubTestClient.Create(factory, token);

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("403"));
    }

    // A Co-Host's screens get live updates like a Host's (feature 015, FR-009).
    [TestCase(AccessId.CoHost)]
    [TestCase(AccessId.Host)]
    [TestCase(AccessId.Admin)]
    public async Task PoolSifterToken_Connects(AccessId accessId)
    {
        await using HubTestClient client = HubTestClient.Create(factory, HubTestClient.IssueToken(factory, accessId));

        await client.Connection.StartAsync();

        Assert.That(client.Connection.State, Is.EqualTo(Microsoft.AspNetCore.SignalR.Client.HubConnectionState.Connected));
    }

    [Test]
    public async Task OriginOutsideTheAllowList_IsForbidden()
    {
        string token = HubTestClient.IssueToken(factory, AccessId.Host);
        await using HubTestClient client = HubTestClient.Create(factory, token, origin: "https://evil.example.test");

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("403"));
    }

    [Test]
    public async Task AllowedOrigin_Connects()
    {
        string token = HubTestClient.IssueToken(factory, AccessId.Host);
        await using HubTestClient client = HubTestClient.Create(factory, token, origin: ApiFactory.TestOrigin);

        await client.Connection.StartAsync();

        Assert.That(client.Connection.State, Is.EqualTo(Microsoft.AspNetCore.SignalR.Client.HubConnectionState.Connected));
    }

    [Test]
    public async Task QueryStringToken_IsIgnoredOutsideTheHub()
    {
        string token = HubTestClient.IssueToken(factory, AccessId.Host);
        using HttpClient http = factory.CreateClient();

        using HttpResponseMessage response = await http.GetAsync($"/api/conference/questions/queue?access_token={Uri.EscapeDataString(token)}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task PoolChange_ReachesHostScreensOnly()
    {
        await using HubTestClient host = await ConnectAsync("host");
        await using HubTestClient display = await ConnectAsync("display");
        await JoinedAsync(host, display);

        await Notifier().NotifyAsync(QuestionsChange.Pool, CancellationToken.None);

        Assert.That(await host.WaitForMessageAsync(Wait), Is.True, "the host screen got no signal");
        Assert.That(await display.WaitForMessageAsync(Silence), Is.False, "the display window got a pool signal");
        AssertPayload(host.Received.Single(), "pool", null);
    }

    [Test]
    public async Task QueueChange_ReachesBoth()
    {
        await using HubTestClient host = await ConnectAsync("host");
        await using HubTestClient display = await ConnectAsync("display");
        await JoinedAsync(host, display);

        await Notifier().NotifyAsync(QuestionsChange.Queue, CancellationToken.None);

        Assert.That(await host.WaitForMessageAsync(Wait), Is.True, "the host screen got no signal");
        Assert.That(await display.WaitForMessageAsync(Wait), Is.True, "the display window got no signal");
        AssertPayload(host.Received.Single(), "queue", null);
        AssertPayload(display.Received.Single(), "queue", null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task DisplayChange_ReachesBothWithTheSwitch(bool isLive)
    {
        await using HubTestClient host = await ConnectAsync("host");
        await using HubTestClient display = await ConnectAsync("display");
        await JoinedAsync(host, display);

        await Notifier().NotifyAsync(QuestionsChange.Display(isLive), CancellationToken.None);

        Assert.That(await host.WaitForMessageAsync(Wait), Is.True, "the host screen got no signal");
        Assert.That(await display.WaitForMessageAsync(Wait), Is.True, "the display window got no signal");
        AssertPayload(host.Received.Single(), "display", isLive);
        AssertPayload(display.Received.Single(), "display", isLive);
    }

    [Test]
    public async Task NoScreen_JoinsTheHostScreens()
    {
        await using HubTestClient client = await ConnectAsync(screen: null);
        await JoinedAsync(client);

        await Notifier().NotifyAsync(QuestionsChange.Pool, CancellationToken.None);

        Assert.That(await client.WaitForMessageAsync(Wait), Is.True);
    }

    private async Task<HubTestClient> ConnectAsync(string? screen)
    {
        HubTestClient client = HubTestClient.Create(factory, HubTestClient.IssueToken(factory, AccessId.Host), screen);
        await client.Connection.StartAsync();
        return client;
    }

    // Every client at once: waiting for one alone would send it signals the others also receive.
    private Task JoinedAsync(params HubTestClient[] clients) => HubTestClient.WaitUntilJoinedAsync(Notifier(), clients);

    private IQuestionsChangedNotifier Notifier() => factory.Services.GetRequiredService<IQuestionsChangedNotifier>();

    // Exactly these two properties: a signal never carries question data (spec FR-004, SC-008).
    private static void AssertPayload(JsonElement payload, string area, bool? isDisplayLive)
    {
        string[] names = payload.EnumerateObject().Select(property => property.Name).Order().ToArray();
        Assert.That(names, Is.EqualTo(new[] { "area", "isDisplayLive" }));
        Assert.That(payload.GetProperty("area").GetString(), Is.EqualTo(area));
        JsonElement live = payload.GetProperty("isDisplayLive");
        Assert.That(live.ValueKind == JsonValueKind.Null ? (bool?)null : live.GetBoolean(), Is.EqualTo(isDisplayLive));
    }
}
