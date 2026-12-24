using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.IntegrationTests.Api.Hubs;
using Conference.Application.Abstractions;
using Conference.Domain.References;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// Feature 014 end to end, against the real database: real actions through the endpoints send signals to connected
/// screens after they're saved, refused actions send none, and no signal carries question data (spec FR-003 to
/// FR-006, SC-008).
/// </summary>
public class LiveUpdatesFlowTests
{
    private const string Password = "correct horse battery";
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Silence = TimeSpan.FromMilliseconds(500);

    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _host = null!;
    private HubTestClient _hostScreen = null!; // Assigned in SetUpAsync before every test.
    private HubTestClient _displayScreen = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new EndpointsApiFactory();
        _host = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _host.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUpAsync()
    {
        await _factory.ResetDatabaseAsync();
        await _factory.SeedUserAsync("host", Password, AccessId.Host);
        await _factory.SeedUserAsync("admin", Password, AccessId.Admin);
        string hostToken = (await EndpointsApiFactory.LoginAsync(_host, "host", Password)).AccessToken;
        EndpointsApiFactory.UseToken(_host, hostToken);

        using HttpClient adminLogin = _factory.CreateClient();
        string adminToken = (await EndpointsApiFactory.LoginAsync(adminLogin, "admin", Password)).AccessToken;

        _hostScreen = HubTestClient.Create(_factory, hostToken, "host");
        _displayScreen = HubTestClient.Create(_factory, adminToken, "display");
        await _hostScreen.Connection.StartAsync();
        await _displayScreen.Connection.StartAsync();
        await HubTestClient.WaitUntilJoinedAsync(
            _factory.Services.GetRequiredService<IQuestionsChangedNotifier>(), _hostScreen, _displayScreen);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _hostScreen.DisposeAsync();
        await _displayScreen.DisposeAsync();
    }

    private async Task<int> SubmitAsync(string question = "What is a hub?")
    {
        using HttpResponseMessage response = await _host.PostAsJsonAsync(
            "/api/conference/questions", new { question, askedBy = "Ana", church = "Grace Baptist" });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetInt32();
    }

    private static string Area(JsonElement payload) => payload.GetProperty("area").GetString()!; // the hub always sends it

    [Test]
    public async Task GuestQuestion_ReachesHostScreensOnly()
    {
        await SubmitAsync();

        Assert.That(await _hostScreen.WaitForMessageAsync(Wait), Is.True, "the host screen got no signal");
        Assert.That(await _displayScreen.WaitForMessageAsync(Silence), Is.False, "the display got a pool signal");
        Assert.That(Area(_hostScreen.Received.Single()), Is.EqualTo("pool"));
    }

    [Test]
    public async Task QueueThenDone_ReachBoth()
    {
        int id = await SubmitAsync();
        await _hostScreen.WaitForMessageAsync(Wait);
        _hostScreen.Reset();

        using HttpResponseMessage queued = await _host.PostAsync($"/api/conference/questions/{id}/queue", null);
        Assert.That(queued.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await _hostScreen.WaitForMessageAsync(Wait), Is.True);
        Assert.That(await _displayScreen.WaitForMessageAsync(Wait), Is.True);

        using HttpResponseMessage done = await _host.PostAsync($"/api/conference/questions/{id}/done", null);
        Assert.That(done.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await _hostScreen.WaitForMessageAsync(Wait), Is.True);
        Assert.That(await _displayScreen.WaitForMessageAsync(Wait), Is.True);

        Assert.Multiple(() =>
        {
            Assert.That(_hostScreen.Received.Select(Area), Is.EqualTo(new[] { "queue", "queue" }));
            Assert.That(_displayScreen.Received.Select(Area), Is.EqualTo(new[] { "queue", "queue" }));
        });
    }

    [Test]
    public async Task Switch_ReachesBothWithItsPosition()
    {
        using HttpResponseMessage response = await _host.PutAsJsonAsync("/api/conference/display/switch", new { isLive = true });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        Assert.That(await _hostScreen.WaitForMessageAsync(Wait), Is.True);
        Assert.That(await _displayScreen.WaitForMessageAsync(Wait), Is.True);
        JsonElement payload = _displayScreen.Received.Single();
        Assert.Multiple(() =>
        {
            Assert.That(Area(payload), Is.EqualTo("display"));
            Assert.That(payload.GetProperty("isDisplayLive").GetBoolean(), Is.True);
        });
    }

    // Feature 015, SC-001: a Co-Host's work reaches the Host's open screen like another Host's would.
    [Test]
    public async Task CoHostReject_ReachesTheHostScreen()
    {
        int id = await SubmitAsync();
        await _hostScreen.WaitForMessageAsync(Wait);
        _hostScreen.Reset();
        await _factory.SeedUserAsync("cohost", Password, AccessId.CoHost);
        using HttpClient coHost = _factory.CreateClient();
        EndpointsApiFactory.UseToken(coHost, (await EndpointsApiFactory.LoginAsync(coHost, "cohost", Password)).AccessToken);

        using HttpResponseMessage rejected = await coHost.PostAsync($"/api/conference/questions/{id}/reject", null);

        Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.OK), await rejected.Content.ReadAsStringAsync());
        Assert.That(await _hostScreen.WaitForMessageAsync(Wait), Is.True, "the host screen got no signal");
        Assert.That(Area(_hostScreen.Received.Single()), Is.EqualTo("pool"));
    }

    [Test]
    public async Task RefusedAction_SendsNothing()
    {
        int id = await SubmitAsync();
        await _hostScreen.WaitForMessageAsync(Wait);
        _hostScreen.Reset();

        using HttpResponseMessage done = await _host.PostAsync($"/api/conference/questions/{id}/done", null); // still Waiting
        Assert.That(done.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), await done.Content.ReadAsStringAsync());

        Assert.Multiple(async () =>
        {
            Assert.That(await _hostScreen.WaitForMessageAsync(Silence), Is.False);
            Assert.That(await _displayScreen.WaitForMessageAsync(Silence), Is.False);
        });
    }

    [Test]
    public async Task NoSignal_CarriesQuestionData()
    {
        int id = await SubmitAsync("A very particular question?");
        await _host.PostAsync($"/api/conference/questions/{id}/queue", null);
        await _host.PutAsJsonAsync("/api/conference/display/switch", new { isLive = true });
        await Task.Delay(Silence);

        string everything = string.Join('\n', _hostScreen.Received.Concat(_displayScreen.Received).Select(p => p.GetRawText()));
        Assert.Multiple(() =>
        {
            Assert.That(everything, Does.Not.Contain("particular"));
            Assert.That(everything, Does.Not.Contain("Ana"));
            Assert.That(everything, Does.Not.Contain("Grace"));
            Assert.That(_hostScreen.Received, Has.Count.EqualTo(3), "pool, queue and display signals all arrived");
        });
    }
}
