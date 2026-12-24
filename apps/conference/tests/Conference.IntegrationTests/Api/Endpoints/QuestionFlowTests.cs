using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// The question workflow end to end: submit (US1), review (US2), queue and reject (US3), done and send back (US4).
/// Quickstart rows 1–9 and 17.
/// </summary>
public class QuestionFlowTests
{
    private const string Password = "correct horse battery";
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _client = null!;
    private Guid _hostId;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new EndpointsApiFactory();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUpAsync()
    {
        EndpointsApiFactory.UseToken(_client, null);
        await _factory.ResetDatabaseAsync();
        await _factory.SeedUserAsync("admin", Password, AccessId.Admin);
        _hostId = await _factory.SeedUserAsync("host", Password, AccessId.Host);
    }

    private async Task SignInAsync(string username)
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, username, Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);
    }

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private Task<HttpResponseMessage> SubmitAsync(object body) => _client.PostAsJsonAsync("/api/conference/questions", body);

    private async Task<int> SubmitIdAsync(string question, string? askedBy = null)
    {
        using HttpResponseMessage response = await SubmitAsync(new { question, askedBy });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        return (await BodyAsync(response)).GetProperty("id").GetInt32();
    }

    private async Task<QuestionPool> StoredAsync(int id)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        ConferenceDbContext context = scope.ServiceProvider.GetRequiredService<ConferenceDbContext>();
        return await context.Questions.AsNoTracking().SingleAsync(q => q.Id == id, CancellationToken.None);
    }

    // ---------- US1: submit ----------

    [Test]
    public async Task AnonymousSubmit_Returns201WithLocationAndWaitingQuestion()
    {
        using HttpResponseMessage response = await SubmitAsync(new { question = "How do I deploy to Render?", askedBy = "Ana" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        JsonElement body = await BodyAsync(response);
        int id = body.GetProperty("id").GetInt32();
        Assert.Multiple(() =>
        {
            // [controller] keeps the controller's casing ("Questions"); routes ignore case, so the test does too.
            Assert.That(response.Headers.Location?.ToString(), Does.EndWith($"/api/conference/questions/{id}").IgnoreCase);
            Assert.That(body.GetProperty("question").GetString(), Is.EqualTo("How do I deploy to Render?"));
            Assert.That(body.GetProperty("askedBy").GetString(), Is.EqualTo("Ana"));
            Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("Waiting"));
            Assert.That(body.GetProperty("position").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(body.TryGetProperty("submittedAt", out _), Is.True);
        });
    }

    [Test]
    public async Task BlankName_IsAnonymous()
    {
        using HttpResponseMessage response = await SubmitAsync(new { question = "Why?", askedBy = "   " });

        JsonElement body = await BodyAsync(response);
        Assert.That(body.GetProperty("askedBy").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task SignedInHost_CanSubmitToo()
    {
        await SignInAsync("host");

        using HttpResponseMessage response = await SubmitAsync(new { question = "Hosts ask too?" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    [Test]
    public async Task MissingQuestion_Returns400TextRequired()
    {
        using HttpResponseMessage response = await SubmitAsync(new { askedBy = "Ana" });

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Question.TextRequired"));
        });
    }

    // ---------- Feature 013: the guest's church ----------

    [Test]
    public async Task SubmitWithChurch_Returns201_AndStoresItTrimmed()
    {
        using HttpResponseMessage response = await SubmitAsync(new { question = "Why?", askedBy = "Ana", church = "  Grace Baptist  " });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        QuestionPool stored = await StoredAsync((await BodyAsync(response)).GetProperty("id").GetInt32());
        Assert.That(stored.OtherDetails.Church, Is.EqualTo("Grace Baptist"));
    }

    [Test]
    public async Task Church_IsInTheSubmitAnswer_AndInEveryHostRead()
    {
        using HttpResponseMessage submitted = await SubmitAsync(new { question = "Why?", askedBy = "Ana", church = "  Grace Baptist  " });
        JsonElement created = await BodyAsync(submitted);
        int id = created.GetProperty("id").GetInt32();
        await SignInAsync("host");
        using HttpResponseMessage queue = await _client.PostAsync($"/api/conference/questions/{id}/queue", null);
        Assert.That(queue.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using HttpResponseMessage listResponse = await _client.GetAsync("/api/conference/questions");
        using HttpResponseMessage getResponse = await _client.GetAsync($"/api/conference/questions/{id}");
        using HttpResponseMessage queueResponse = await _client.GetAsync("/api/conference/questions/queue");
        JsonElement listed = (await BodyAsync(listResponse)).EnumerateArray().Single(q => q.GetProperty("id").GetInt32() == id);
        JsonElement single = await BodyAsync(getResponse);
        JsonElement queued = (await BodyAsync(queueResponse)).GetProperty("questions").EnumerateArray().Single();

        Assert.Multiple(() =>
        {
            // The 201 repeats what this guest just typed (spec FR-011, research R5).
            Assert.That(created.GetProperty("church").GetString(), Is.EqualTo("Grace Baptist"));
            Assert.That(listed.GetProperty("church").GetString(), Is.EqualTo("Grace Baptist"));
            Assert.That(single.GetProperty("church").GetString(), Is.EqualTo("Grace Baptist"));
            Assert.That(queued.GetProperty("church").GetString(), Is.EqualTo("Grace Baptist"));
        });
    }

    [Test]
    public async Task SubmitWithoutChurch_AnswersChurchNull()
    {
        using HttpResponseMessage response = await SubmitAsync(new { question = "Why?" });

        Assert.That((await BodyAsync(response)).GetProperty("church").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task SubmitWithoutChurchProperty_Returns201()
    {
        // An old web app sends no church at all (research R7).
        using HttpResponseMessage response = await SubmitAsync(new { question = "Why?", askedBy = "Ana" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    [Test]
    public async Task ChurchOver60_Returns400ChurchTooLong()
    {
        using HttpResponseMessage response = await SubmitAsync(new { question = "Why?", church = new string('c', 61) });

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Question.ChurchTooLong"));
            Assert.That(body.GetProperty("errors").TryGetProperty("church", out _), Is.True);
        });
    }

    [Test]
    public async Task LongNameAndLongChurch_Returns400ValidationFailedWithBothFields()
    {
        using HttpResponseMessage response = await SubmitAsync(
            new { question = "Why?", askedBy = new string('a', 51), church = new string('c', 61) });

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo(Error.ValidationFailedCode));
            Assert.That(body.GetProperty("errors").TryGetProperty("askedBy", out _), Is.True);
            Assert.That(body.GetProperty("errors").TryGetProperty("church", out _), Is.True);
        });
    }

    [Test]
    public async Task Audit_GuestIsSystemIdentity_HostIsTheirOwnId()
    {
        int guestQuestion = await SubmitIdAsync("From a guest?");
        await SignInAsync("host");
        int hostQuestion = await SubmitIdAsync("From a host?");

        QuestionPool guest = await StoredAsync(guestQuestion);
        QuestionPool host = await StoredAsync(hostQuestion);
        Assert.Multiple(() =>
        {
            Assert.That(guest.CreatedBy, Is.EqualTo(SystemIdentity.Id));
            Assert.That(host.CreatedBy, Is.EqualTo(_hostId));
        });
    }

    // ---------- US2: review ----------

    [TestCase("/api/conference/questions")]
    [TestCase("/api/conference/questions/1")]
    public async Task Anonymous_CannotRead_Returns401(string path)
    {
        using HttpResponseMessage response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase("host")]
    [TestCase("admin")]
    public async Task HostOrAdmin_ListsSubmittedQuestions(string username)
    {
        int id = await SubmitIdAsync("Listed?");
        await SignInAsync(username);

        using HttpResponseMessage response = await _client.GetAsync("/api/conference/questions");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        JsonElement body = await BodyAsync(response);
        Assert.That(body.EnumerateArray().Select(q => q.GetProperty("id").GetInt32()), Does.Contain(id));
    }

    [Test]
    public async Task List_ResponseHasNoAuditFields()
    {
        await SubmitIdAsync("Audit fields hidden?");
        await SignInAsync("host");

        using HttpResponseMessage response = await _client.GetAsync("/api/conference/questions");

        JsonElement first = (await BodyAsync(response)).EnumerateArray().First();
        string[] names = first.EnumerateObject().Select(p => p.Name).ToArray();
        Assert.That(names, Is.EquivalentTo(new[] { "id", "question", "askedBy", "church", "status", "submittedAt", "position" }));
    }

    [Test]
    public async Task List_UnknownStatus_Returns400InvalidStatus()
    {
        await SignInAsync("host");

        using HttpResponseMessage response = await _client.GetAsync("/api/conference/questions?status=foo");

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Question.InvalidStatus"));
        });
    }

    [Test]
    public async Task GetById_KnownId_ReturnsIt()
    {
        int id = await SubmitIdAsync("Find me?");
        await SignInAsync("host");

        using HttpResponseMessage response = await _client.GetAsync($"/api/conference/questions/{id}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await BodyAsync(response)).GetProperty("question").GetString(), Is.EqualTo("Find me?"));
    }

    [Test]
    public async Task GetById_UnknownId_Returns404NotFound()
    {
        await SignInAsync("host");

        using HttpResponseMessage response = await _client.GetAsync("/api/conference/questions/999999");

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Question.NotFound"));
        });
    }

    [Test]
    public async Task GetById_NotANumber_Returns404()
    {
        await SignInAsync("host");

        using HttpResponseMessage response = await _client.GetAsync("/api/conference/questions/abc");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // ---------- US3: queue and reject ----------

    private Task<HttpResponseMessage> ActAsync(int id, string action) => _client.PostAsync($"/api/conference/questions/{id}/{action}", null);

    private async Task<JsonElement> ActOkAsync(int id, string action)
    {
        using HttpResponseMessage response = await ActAsync(id, action);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{action} {id}: {await response.Content.ReadAsStringAsync()}");
        return await BodyAsync(response);
    }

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
    public async Task Queue_ThreeQuestions_GetPositions1To3_InOrder()
    {
        int a = await SubmitIdAsync("A?"), b = await SubmitIdAsync("B?"), c = await SubmitIdAsync("C?");
        await SignInAsync("host");

        JsonElement[] queued = [await ActOkAsync(a, "queue"), await ActOkAsync(b, "queue"), await ActOkAsync(c, "queue")];

        Assert.Multiple(() =>
        {
            Assert.That(queued.Select(q => q.GetProperty("position").GetInt32()), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(queued.Select(q => q.GetProperty("status").GetString()), Has.All.EqualTo("InQueue"));
        });
    }

    [Test]
    public async Task Queue_AlreadyQueued_Returns409NotWaiting()
    {
        int a = await SubmitIdAsync("A?");
        await SignInAsync("host");
        await ActOkAsync(a, "queue");

        using HttpResponseMessage again = await ActAsync(a, "queue");

        await AssertProblemAsync(again, HttpStatusCode.Conflict, "Question.NotWaiting");
    }

    [Test]
    public async Task Reject_Waiting_HidesItFromTheDefaultList_AndItCannotBeQueued()
    {
        int a = await SubmitIdAsync("Spam?");
        await SignInAsync("host");

        JsonElement rejected = await ActOkAsync(a, "reject");
        using HttpResponseMessage list = await _client.GetAsync("/api/conference/questions");
        using HttpResponseMessage queue = await ActAsync(a, "queue");
        int[] listed = (await BodyAsync(list)).EnumerateArray().Select(q => q.GetProperty("id").GetInt32()).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(rejected.GetProperty("status").GetString(), Is.EqualTo("Rejected"));
            Assert.That(listed, Does.Not.Contain(a));
        });
        await AssertProblemAsync(queue, HttpStatusCode.Conflict, "Question.NotWaiting");
    }

    [Test]
    public async Task Queue_AtTheLimit_Returns409QueueFull()
    {
        await SignInAsync("host");
        for (int i = 1; i <= 10; i++)
        {
            await ActOkAsync(await SubmitIdAsync($"Q{i}?"), "queue");
        }

        int eleventh = await SubmitIdAsync("Eleventh?");
        using HttpResponseMessage response = await ActAsync(eleventh, "queue");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Queue.Full");
    }

    [Test]
    public async Task Queue_UnknownId_Returns404()
    {
        await SignInAsync("host");

        using HttpResponseMessage response = await ActAsync(999999, "queue");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Question.NotFound");
    }

    // ---------- US4: done and send back ----------

    private async Task<JsonElement> GetAsync(int id)
    {
        using HttpResponseMessage response = await _client.GetAsync($"/api/conference/questions/{id}");
        return await BodyAsync(response);
    }

    [Test]
    public async Task Done_First_MovesTheOthersUp_SendBack_ThenRequeueGoesToTheEnd()
    {
        int a = await SubmitIdAsync("A?"), b = await SubmitIdAsync("B?"), c = await SubmitIdAsync("C?");
        await SignInAsync("host");
        foreach (int id in new[] { a, b, c })
        {
            await ActOkAsync(id, "queue");
        }

        JsonElement done = await ActOkAsync(a, "done");
        int? cAfterDone = (await GetAsync(c)).GetProperty("position").GetInt32();
        JsonElement sentBack = await ActOkAsync(b, "send-back");
        JsonElement requeued = await ActOkAsync(b, "queue");

        Assert.Multiple(() =>
        {
            Assert.That(done.GetProperty("status").GetString(), Is.EqualTo("Done"));
            Assert.That(cAfterDone, Is.EqualTo(2));
            Assert.That(sentBack.GetProperty("status").GetString(), Is.EqualTo("Waiting"));
            Assert.That(requeued.GetProperty("position").GetInt32(), Is.EqualTo(2), "C is now 1, so B goes to 2");
        });
    }

    [TestCase("done")]
    [TestCase("send-back")]
    public async Task DoneOrSendBack_WaitingQuestion_Returns409NotInQueue(string action)
    {
        int a = await SubmitIdAsync("A?");
        await SignInAsync("host");

        using HttpResponseMessage response = await ActAsync(a, action);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Question.NotInQueue");
    }

    [Test]
    public async Task Reject_DoneQuestion_Returns409AlreadyClosed()
    {
        int a = await SubmitIdAsync("A?");
        await SignInAsync("host");
        await ActOkAsync(a, "queue");
        await ActOkAsync(a, "done");

        using HttpResponseMessage response = await ActAsync(a, "reject");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Question.AlreadyClosed");
    }

    // ---------- feature 015: a Co-Host sifts the pool, and can't touch the queue ----------

    [Test]
    public async Task CoHost_QueuesAndRejectsWaiting_ButCannotRejectQueued()
    {
        await _factory.SeedUserAsync("cohost", Password, AccessId.CoHost);
        int a = await SubmitIdAsync("A?");
        int b = await SubmitIdAsync("B?");
        await SignInAsync("host");
        await ActOkAsync(await SubmitIdAsync("Already queued?"), "queue");
        await SignInAsync("cohost");

        JsonElement queued = await ActOkAsync(a, "queue");
        JsonElement rejected = await ActOkAsync(b, "reject");
        int versionBefore = await QueueVersionAsync();
        using HttpResponseMessage refused = await ActAsync(a, "reject");

        Assert.Multiple(() =>
        {
            Assert.That(queued.GetProperty("status").GetString(), Is.EqualTo("InQueue"));
            Assert.That(queued.GetProperty("position").GetInt32(), Is.EqualTo(2), "queued at the end, as for a Host");
            Assert.That(rejected.GetProperty("status").GetString(), Is.EqualTo("Rejected"));
        });
        await AssertProblemAsync(refused, HttpStatusCode.Forbidden, "Queue.ChangeNotAllowed");
        Assert.Multiple(async () =>
        {
            Assert.That((await StoredAsync(a)).QuestionStatusId, Is.EqualTo(QuestionStatusId.InQueue));
            Assert.That(await QueueVersionAsync(), Is.EqualTo(versionBefore), "the refused reject changed the queue");
        });
    }

    private async Task<int> QueueVersionAsync()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/conference/questions/queue");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        return (await BodyAsync(response)).GetProperty("version").GetInt32();
    }

    [TestCase("queue")]
    [TestCase("reject")]
    [TestCase("done")]
    [TestCase("send-back")]
    public async Task Anonymous_CannotChangeQuestions_Returns401(string action)
    {
        int a = await SubmitIdAsync("A?");

        using HttpResponseMessage response = await ActAsync(a, action);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
