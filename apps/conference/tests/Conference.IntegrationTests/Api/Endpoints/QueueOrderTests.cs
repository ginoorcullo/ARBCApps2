using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Domain.References;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>User Story 6 end to end: hosts save a full new queue order (quickstart rows 4–6 and 13).</summary>
public class QueueOrderTests
{
    private const string Password = "correct horse battery";
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _host = null!;
    private HttpClient _otherHost = null!;
    private HttpClient _display = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new EndpointsApiFactory();
        _host = _factory.CreateClient();
        _otherHost = _factory.CreateClient();
        _display = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _host.Dispose();
        _otherHost.Dispose();
        _display.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUpAsync()
    {
        await _factory.ResetDatabaseAsync();
        await _factory.SeedUserAsync("admin", Password, AccessId.Admin);
        await _factory.SeedUserAsync("host", Password, AccessId.Host);
        await _factory.SeedUserAsync("host2", Password, AccessId.Host);
        EndpointsApiFactory.UseToken(_host, (await EndpointsApiFactory.LoginAsync(_host, "host", Password)).AccessToken);
        EndpointsApiFactory.UseToken(_otherHost, (await EndpointsApiFactory.LoginAsync(_otherHost, "host2", Password)).AccessToken);
        EndpointsApiFactory.UseToken(_display, (await EndpointsApiFactory.LoginAsync(_display, "admin", Password)).AccessToken);
    }

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<int> SubmitAndQueueAsync(HttpClient client, string question)
    {
        using HttpResponseMessage submitted = await client.PostAsJsonAsync("/api/conference/questions", new { question });
        int id = (await BodyAsync(submitted)).GetProperty("id").GetInt32();
        using HttpResponseMessage queued = await client.PostAsync($"/api/conference/questions/{id}/queue", null);
        Assert.That(queued.StatusCode, Is.EqualTo(HttpStatusCode.OK), await queued.Content.ReadAsStringAsync());
        return id;
    }

    private async Task<JsonElement> QueueAsync()
    {
        using HttpResponseMessage response = await _host.GetAsync("/api/conference/questions/queue");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return await BodyAsync(response);
    }

    private Task<HttpResponseMessage> SaveOrderAsync(int version, params int[] questionIds) =>
        _host.PutAsJsonAsync("/api/conference/questions/queue/order", new { version, questionIds });

    private static int[] Order(JsonElement queue) =>
        queue.GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("id").GetInt32()).ToArray();

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(status));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo(code));
        });
    }

    [Test]
    public async Task SaveWithCurrentVersion_Reorders_ThenTheOldVersionIsRefused()
    {
        int a = await SubmitAndQueueAsync(_host, "A?"), b = await SubmitAndQueueAsync(_host, "B?"), c = await SubmitAndQueueAsync(_host, "C?");
        JsonElement before = await QueueAsync();
        int version = before.GetProperty("version").GetInt32();

        using HttpResponseMessage saved = await SaveOrderAsync(version, c, a, b);
        JsonElement after = await BodyAsync(saved);
        using HttpResponseMessage stale = await SaveOrderAsync(version, a, b, c);

        Assert.Multiple(() =>
        {
            Assert.That(version, Is.EqualTo(3));
            Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(Order(after), Is.EqualTo(new[] { c, a, b }));
            Assert.That(after.GetProperty("version").GetInt32(), Is.EqualTo(4));
            Assert.That(after.GetProperty("questions")[0].GetProperty("position").GetInt32(), Is.EqualTo(1));
        });
        await AssertProblemAsync(stale, HttpStatusCode.Conflict, "Queue.Changed");
    }

    [Test]
    public async Task WhileLive_MovingTheOnScreenQuestion_Returns409()
    {
        int a = await SubmitAndQueueAsync(_host, "On screen?"), b = await SubmitAndQueueAsync(_host, "Next?");
        using HttpResponseMessage live = await _host.PutAsJsonAsync("/api/conference/display/switch", new { isLive = true });
        int version = (await QueueAsync()).GetProperty("version").GetInt32();

        using HttpResponseMessage response = await SaveOrderAsync(version, b, a);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Queue.OnAirMustStayFirst");
    }

    [Test]
    public async Task OrderMissingAQueuedQuestion_Returns400InvalidOrder()
    {
        int a = await SubmitAndQueueAsync(_host, "A?");
        await SubmitAndQueueAsync(_host, "B?");
        int version = (await QueueAsync()).GetProperty("version").GetInt32();

        using HttpResponseMessage response = await SaveOrderAsync(version, a);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Queue.InvalidOrder");
    }

    [Test]
    public async Task AnotherHostQueuesBetweenLoadAndSave_Returns409QueueChanged()
    {
        int a = await SubmitAndQueueAsync(_host, "A?"), b = await SubmitAndQueueAsync(_host, "B?");
        int version = (await QueueAsync()).GetProperty("version").GetInt32();
        await SubmitAndQueueAsync(_otherHost, "Arrives in between?");

        using HttpResponseMessage response = await SaveOrderAsync(version, b, a);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Queue.Changed");
    }

    [Test]
    public async Task ReadingTheDisplay_DoesNotChangeTheQueueVersion()
    {
        await SubmitAndQueueAsync(_host, "Shown?");
        using HttpResponseMessage live = await _host.PutAsJsonAsync("/api/conference/display/switch", new { isLive = true });
        int before = (await QueueAsync()).GetProperty("version").GetInt32();

        for (int i = 0; i < 3; i++)
        {
            using HttpResponseMessage shown = await _display.GetAsync("/api/conference/display");
            Assert.That(shown.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        Assert.That((await QueueAsync()).GetProperty("version").GetInt32(), Is.EqualTo(before));
    }

    [TestCase("GET", "/api/conference/questions/queue")]
    [TestCase("PUT", "/api/conference/questions/queue/order")]
    public async Task Anonymous_Returns401(string method, string path)
    {
        using HttpClient anonymous = _factory.CreateClient();
        using HttpRequestMessage request = new(new HttpMethod(method), path)
        {
            Content = method == "PUT" ? JsonContent.Create(new { version = 0, questionIds = Array.Empty<int>() }) : null,
        };

        using HttpResponseMessage response = await anonymous.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
