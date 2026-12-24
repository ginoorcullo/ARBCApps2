using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Domain.References;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// User Story 5 end to end: a host works the switch on one device; the display, signed in as an Admin, follows on
/// another (quickstart rows 10–16). Two clients stand in for the two devices.
/// </summary>
public class DisplayTests
{
    private const string Password = "correct horse battery";
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _host = null!;
    private HttpClient _display = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new EndpointsApiFactory();
        _host = _factory.CreateClient();
        _display = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _host.Dispose();
        _display.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUpAsync()
    {
        await _factory.ResetDatabaseAsync();
        await _factory.SeedUserAsync("admin", Password, AccessId.Admin);
        await _factory.SeedUserAsync("host", Password, AccessId.Host);
        EndpointsApiFactory.UseToken(_host, (await EndpointsApiFactory.LoginAsync(_host, "host", Password)).AccessToken);
        EndpointsApiFactory.UseToken(_display, (await EndpointsApiFactory.LoginAsync(_display, "admin", Password)).AccessToken);
    }

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<int> SubmitAndQueueAsync(string question, string? askedBy = null, string? church = null)
    {
        using HttpResponseMessage submitted = await _host.PostAsJsonAsync("/api/conference/questions", new { question, askedBy, church });
        int id = (await BodyAsync(submitted)).GetProperty("id").GetInt32();
        using HttpResponseMessage queued = await _host.PostAsync($"/api/conference/questions/{id}/queue", null);
        Assert.That(queued.StatusCode, Is.EqualTo(HttpStatusCode.OK), await queued.Content.ReadAsStringAsync());
        return id;
    }

    private async Task SetSwitchAsync(bool isLive)
    {
        using HttpResponseMessage response = await _host.PutAsJsonAsync("/api/conference/display/switch", new { isLive });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> ReadDisplayAsync(HttpClient client)
    {
        using HttpResponseMessage response = await client.GetAsync("/api/conference/display");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return await BodyAsync(response);
    }

    private Task<JsonElement> DisplayAsync() => ReadDisplayAsync(_display);

    [Test]
    public async Task Display_IsAdminOnly()
    {
        using HttpClient anonymous = _factory.CreateClient();

        using HttpResponseMessage asAnonymous = await anonymous.GetAsync("/api/conference/display");
        using HttpResponseMessage asHost = await _host.GetAsync("/api/conference/display");

        Assert.Multiple(() =>
        {
            Assert.That(asAnonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(asHost.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        });
    }

    [Test]
    public async Task Off_Live_Done_Off_TheDisplayFollowsTheHost()
    {
        await SubmitAndQueueAsync("How do I deploy to Render?", "Ana");
        await SubmitAndQueueAsync("What is CQRS?");
        int first = (await BodyAsync(await _host.GetAsync("/api/conference/questions?status=InQueue"))).EnumerateArray().First().GetProperty("id").GetInt32();

        JsonElement whileOff = await DisplayAsync();
        await SetSwitchAsync(true);
        JsonElement whileLive = await DisplayAsync();
        using HttpResponseMessage done = await _host.PostAsync($"/api/conference/questions/{first}/done", null);
        JsonElement afterDone = await DisplayAsync();
        await SetSwitchAsync(false);
        JsonElement afterOff = await DisplayAsync();

        Assert.Multiple(() =>
        {
            Assert.That(whileOff.GetProperty("isShowing").GetBoolean(), Is.False);
            Assert.That(whileOff.GetProperty("question").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(whileLive.GetProperty("question").GetString(), Is.EqualTo("How do I deploy to Render?"));
            Assert.That(whileLive.GetProperty("askedBy").GetString(), Is.EqualTo("Ana"));
            Assert.That(afterDone.GetProperty("question").GetString(), Is.EqualTo("What is CQRS?"));
            Assert.That(afterDone.GetProperty("askedBy").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(afterOff.GetProperty("isShowing").GetBoolean(), Is.False);
        });
    }

    [Test]
    public async Task DisplayResponse_HasOnlyTextAndAsker()
    {
        await SubmitAndQueueAsync("Shape?", "Ana");
        await SetSwitchAsync(true);

        JsonElement display = await DisplayAsync();

        // isLive is about the switch, not question data, so feature 005's FR-023 still holds (feature 009, R2).
        Assert.That(display.EnumerateObject().Select(p => p.Name), Is.EquivalentTo(new[] { "isShowing", "isLive", "question", "askedBy" }));
    }

    [Test]
    public async Task ChurchOnlyQuestion_OnTheDisplay_ShowsNoChurchAndNoName()
    {
        await SubmitAndQueueAsync("Whose church?", askedBy: null, church: "Grace Baptist");
        await SetSwitchAsync(true);

        using HttpResponseMessage response = await _display.GetAsync("/api/conference/display");
        string raw = await response.Content.ReadAsStringAsync();
        JsonElement display = JsonDocument.Parse(raw).RootElement;

        // Feature 013, spec FR-010 and SC-003: the church never leaves the server for the display.
        Assert.Multiple(() =>
        {
            Assert.That(display.EnumerateObject().Select(p => p.Name), Is.EquivalentTo(new[] { "isShowing", "isLive", "question", "askedBy" }));
            Assert.That(display.GetProperty("question").GetString(), Is.EqualTo("Whose church?"));
            Assert.That(display.GetProperty("askedBy").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(raw, Does.Not.Contain("Grace Baptist"));
        });
    }

    [Test]
    public async Task LiveWithEmptyQueue_ShowsNothing_ThenShowsTheFirstQuestionQueued()
    {
        await SetSwitchAsync(true);
        JsonElement empty = await DisplayAsync();

        await SubmitAndQueueAsync("Arrives later?");
        JsonElement later = await DisplayAsync();

        Assert.Multiple(() =>
        {
            Assert.That(empty.GetProperty("isShowing").GetBoolean(), Is.False);
            Assert.That(later.GetProperty("question").GetString(), Is.EqualTo("Arrives later?"));
        });
    }

    [Test]
    public async Task IsLive_TellsOffFromLiveWithAnEmptyQueue()
    {
        JsonElement off = await DisplayAsync();
        await SetSwitchAsync(true);
        JsonElement liveEmpty = await DisplayAsync();
        await SubmitAndQueueAsync("Now showing?");
        JsonElement showing = await DisplayAsync();

        Assert.Multiple(() =>
        {
            Assert.That(off.GetProperty("isShowing").GetBoolean(), Is.False);
            Assert.That(off.GetProperty("isLive").GetBoolean(), Is.False);
            Assert.That(liveEmpty.GetProperty("isShowing").GetBoolean(), Is.False);
            Assert.That(liveEmpty.GetProperty("isLive").GetBoolean(), Is.True);
            Assert.That(liveEmpty.GetProperty("question").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(showing.GetProperty("isShowing").GetBoolean(), Is.True);
            Assert.That(showing.GetProperty("isLive").GetBoolean(), Is.True);
        });
    }

    [Test]
    public async Task Showing_DoesNotChangeTheQuestion()
    {
        int id = await SubmitAndQueueAsync("Stays queued?");
        await SetSwitchAsync(true);

        for (int i = 0; i < 3; i++)
        {
            await DisplayAsync();
        }

        JsonElement question = await BodyAsync(await _host.GetAsync($"/api/conference/questions/{id}"));
        Assert.Multiple(() =>
        {
            Assert.That(question.GetProperty("status").GetString(), Is.EqualTo("InQueue"));
            Assert.That(question.GetProperty("position").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Switch_SetTwice_IsFine_AndHostCanReadIt()
    {
        await SetSwitchAsync(true);
        await SetSwitchAsync(true);

        JsonElement position = await BodyAsync(await _host.GetAsync("/api/conference/display/switch"));

        Assert.That(position.GetProperty("isLive").GetBoolean(), Is.True);
    }

    [Test]
    public async Task Switch_MissingIsLive_Returns400()
    {
        using HttpResponseMessage response = await _host.PutAsJsonAsync("/api/conference/display/switch", new { });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Switch_IsStored_SoANewAppInstanceStillSeesIt()
    {
        await SubmitAndQueueAsync("Survives a restart?");
        await SetSwitchAsync(true);

        // A second factory is a fresh API process on the same database, like Render waking the app up.
        using EndpointsApiFactory restarted = new();
        using HttpClient display = restarted.CreateClient();
        EndpointsApiFactory.UseToken(display, (await EndpointsApiFactory.LoginAsync(display, "admin", Password)).AccessToken);

        JsonElement shown = await ReadDisplayAsync(display);

        Assert.That(shown.GetProperty("question").GetString(), Is.EqualTo("Survives a restart?"));
    }
}
