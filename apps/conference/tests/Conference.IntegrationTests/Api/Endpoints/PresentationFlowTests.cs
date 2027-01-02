using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Application.Presentations;
using Conference.Domain.References;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// Uploading and presenting through the real API (feature 016, US1, US4; contracts/presentations-api.md), and since
/// feature 018 across a restart. Presentations are kept in the factory's in-memory bucket
/// (<see cref="ApiFactory.Storage"/>), which a second factory can share to stand for a restart.
/// </summary>
public class PresentationFlowTests
{
    private EndpointsApiFactory _factory = null!; // Assigned in SetUp before each test.
    private readonly Guid _speakerAId = Guid.NewGuid();
    private readonly Guid _speakerBId = Guid.NewGuid();
    private readonly Guid _hostId = Guid.NewGuid();
    private string _speakerA = null!;
    private string _speakerB = null!;
    private string _admin = null!;

    [SetUp]
    public async Task SetUpAsync()
    {
        // A new API per test: the store is a singleton, so each test starts with nothing uploaded.
        _factory = new EndpointsApiFactory();
        await _factory.ResetDatabaseAsync();
        _speakerA = TestHubTokens.Issue(AccessId.Speaker, _speakerAId, "speaker-a Tester");
        _speakerB = TestHubTokens.Issue(AccessId.Speaker, _speakerBId, "speaker-b Tester");
        _admin = TestHubTokens.Issue(AccessId.Admin);
        // Who the Speakers are, as identity knows them. The host isn't in the list.
        _factory.Identity.HasSpeakers(
            new SpeakerDto(_speakerAId, "speaker-a", "Tester"),
            new SpeakerDto(_speakerBId, "speaker-b", "Tester"));
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    private HttpClient Client(string token)
    {
        HttpClient client = _factory.CreateClient();
        EndpointsApiFactory.UseToken(client, token);
        return client;
    }

    /// <summary>A "JPEG": the right first bytes, then the page number, so pages can be told apart.</summary>
    private static byte[] Page(int number) => [0xFF, 0xD8, 0xFF, (byte)number, 1, 2, 3];

    private static ByteArrayContent Picture(byte[] bytes, string contentType = "image/jpeg")
    {
        ByteArrayContent content = new(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        string text = await response.Content.ReadAsStringAsync();
        Assert.That(response.IsSuccessStatusCode, Is.True, $"{(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<string> StartAsync(HttpClient client, int pageCount, Guid? speakerId = null)
    {
        using HttpResponseMessage started = await client.PostAsJsonAsync("/api/conference/presentations/uploads", new { speakerId, fileName = "talk.pdf", pageCount });
        Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.Created), await started.Content.ReadAsStringAsync());
        return (await JsonAsync(started)).GetProperty("uploadId").GetString()!;
    }

    private static async Task<JsonElement> UploadAsync(HttpClient client, int pageCount, Guid? speakerId = null)
    {
        string uploadId = await StartAsync(client, pageCount, speakerId);
        for (int number = 1; number <= pageCount; number++)
        {
            using HttpResponseMessage put = await client.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/{number}", Picture(Page(number)));
            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), await put.Content.ReadAsStringAsync());
        }

        using HttpResponseMessage completed = await client.PostAsync($"/api/conference/presentations/uploads/{uploadId}/complete", null);
        return await JsonAsync(completed);
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.TryGetProperty("code", out JsonElement code) ? code.GetString() : null;
    }

    [Test]
    public async Task Speaker_Uploads_Presents_Turns_AndStops()
    {
        using HttpClient a = Client(_speakerA);
        JsonElement presentation = await UploadAsync(a, 3);
        string id = presentation.GetProperty("id").GetString()!;

        JsonElement list = await JsonAsync(await a.GetAsync("/api/conference/presentations"));
        using HttpResponseMessage page = await a.GetAsync($"/api/conference/presentations/{id}/pages/2");
        byte[] pageBytes = await page.Content.ReadAsByteArrayAsync();

        JsonElement shown = await JsonAsync(await a.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 2 }));
        JsonElement turned = await JsonAsync(await a.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 3 }));
        JsonElement stopped = await JsonAsync(await a.DeleteAsync("/api/conference/presentations/screen"));

        Assert.Multiple(() =>
        {
            Assert.That(presentation.GetProperty("pageCount").GetInt32(), Is.EqualTo(3));
            Assert.That(presentation.GetProperty("ownerName").GetString(), Is.EqualTo("speaker-a Tester"));
            Assert.That(presentation.GetProperty("uploadedByAdmin").GetBoolean(), Is.False);
            Assert.That(list.GetArrayLength(), Is.EqualTo(1));
            Assert.That(pageBytes, Is.EqualTo(Page(2)));
            Assert.That(page.Content.Headers.ContentType?.MediaType, Is.EqualTo("image/jpeg"));
            Assert.That(page.Headers.CacheControl?.NoStore, Is.True);
            Assert.That(shown.GetProperty("current").GetProperty("pageNumber").GetInt32(), Is.EqualTo(2));
            Assert.That(turned.GetProperty("revision").GetInt64(), Is.GreaterThan(shown.GetProperty("revision").GetInt64()));
            Assert.That(stopped.GetProperty("current").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(stopped.GetProperty("revision").GetInt64(), Is.GreaterThan(turned.GetProperty("revision").GetInt64()));
        });
    }

    [Test]
    public async Task AnotherSpeaker_CantRemoveOrShow_ButReadsPagesWhileOnScreen()
    {
        using HttpClient a = Client(_speakerA);
        using HttpClient b = Client(_speakerB);
        string id = (await UploadAsync(a, 2)).GetProperty("id").GetString()!;

        using HttpResponseMessage remove = await b.DeleteAsync($"/api/conference/presentations/{id}");
        using HttpResponseMessage show = await b.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 1 });
        using HttpResponseMessage pageBefore = await b.GetAsync($"/api/conference/presentations/{id}/pages/1");
        await JsonAsync(await a.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 1 }));
        using HttpResponseMessage pageWhileShown = await b.GetAsync($"/api/conference/presentations/{id}/pages/1");

        Assert.Multiple(async () =>
        {
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(await CodeAsync(remove), Is.EqualTo("Presentation.NotYours"));
            Assert.That(show.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(pageBefore.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(pageWhileShown.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task Complete_WithAPageMissing_IsIncomplete()
    {
        using HttpClient a = Client(_speakerA);
        string uploadId = await StartAsync(a, 2);
        await a.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/1", Picture(Page(1)));

        using HttpResponseMessage completed = await a.PostAsync($"/api/conference/presentations/uploads/{uploadId}/complete", null);

        Assert.Multiple(async () =>
        {
            Assert.That(completed.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await CodeAsync(completed), Is.EqualTo("Presentation.UploadIncomplete"));
        });
    }

    [Test]
    public async Task AnotherSpeakersUploadId_IsNotFound()
    {
        using HttpClient a = Client(_speakerA);
        using HttpClient b = Client(_speakerB);
        string uploadId = await StartAsync(a, 1);

        using HttpResponseMessage put = await b.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/1", Picture(Page(1)));

        Assert.Multiple(async () =>
        {
            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await CodeAsync(put), Is.EqualTo("Presentation.UploadNotFound"));
        });
    }

    [Test]
    public async Task Admin_UploadsForASpeaker_WhoSeesIt()
    {
        using HttpClient admin = Client(_admin);
        using HttpClient b = Client(_speakerB);

        JsonElement presentation = await UploadAsync(admin, 2, _speakerBId);
        JsonElement bList = await JsonAsync(await b.GetAsync("/api/conference/presentations"));

        Assert.Multiple(() =>
        {
            Assert.That(presentation.GetProperty("ownerId").GetGuid(), Is.EqualTo(_speakerBId));
            Assert.That(presentation.GetProperty("uploadedByAdmin").GetBoolean(), Is.True);
            Assert.That(bList[0].GetProperty("uploadedByAdmin").GetBoolean(), Is.True);
        });
    }

    [Test]
    public async Task Admin_WithoutASpeaker_OrWithAHost_IsSpeakerNotFound()
    {
        using HttpClient admin = Client(_admin);

        using HttpResponseMessage none = await admin.PostAsJsonAsync("/api/conference/presentations/uploads", new { fileName = "talk.pdf", pageCount = 1 });
        using HttpResponseMessage aHost = await admin.PostAsJsonAsync("/api/conference/presentations/uploads", new { speakerId = _hostId, fileName = "talk.pdf", pageCount = 1 });

        Assert.Multiple(async () =>
        {
            Assert.That(none.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await CodeAsync(none), Is.EqualTo("Presentation.SpeakerNotFound"));
            Assert.That(aHost.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Admin_ListsSpeakers_OnlySpeakers_Sorted()
    {
        // Feature 017, contracts/presentations-api.md "ListSpeakers". Seeded users share the last name "Tester", so the
        // first names decide the order.
        using HttpClient admin = Client(_admin);

        JsonElement speakers = await JsonAsync(await admin.GetAsync("/api/conference/presentations/speakers"));

        Assert.Multiple(() =>
        {
            Assert.That(speakers.GetArrayLength(), Is.EqualTo(2));
            Assert.That(speakers.EnumerateArray().Select(s => s.GetProperty("firstName").GetString()), Is.EqualTo(new[] { "speaker-a", "speaker-b" }));
            Assert.That(speakers[1].GetProperty("id").GetGuid(), Is.EqualTo(_speakerBId));
            Assert.That(speakers[1].GetProperty("lastName").GetString(), Is.EqualTo("Tester"));
            Assert.That(speakers.EnumerateArray().Select(s => s.GetProperty("id").GetGuid()), Has.No.Member(_hostId));
        });
    }

    [Test]
    public async Task Admin_SeesEveryone_ASpeakerOnlyThemselves()
    {
        using HttpClient a = Client(_speakerA);
        using HttpClient b = Client(_speakerB);
        using HttpClient admin = Client(_admin);
        await UploadAsync(a, 1);
        await UploadAsync(b, 1);

        JsonElement adminList = await JsonAsync(await admin.GetAsync("/api/conference/presentations"));
        JsonElement aList = await JsonAsync(await a.GetAsync("/api/conference/presentations"));

        Assert.Multiple(() =>
        {
            Assert.That(adminList.GetArrayLength(), Is.EqualTo(2));
            Assert.That(aList.GetArrayLength(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Admin_ListingSpeakers_AsksIdentityAsThemselves()
    {
        using HttpClient admin = Client(_admin);

        await JsonAsync(await admin.GetAsync("/api/conference/presentations/speakers"));

        IdentityRequest asked = _factory.Identity.Requests.Single();
        Assert.Multiple(() =>
        {
            Assert.That(asked.Address, Is.EqualTo(new Uri("https://identity.example.test/api/identity/apps/conference/people?role=Speaker")));
            Assert.That(asked.Authorization, Is.EqualTo($"Bearer {_admin}"));
        });
    }

    [Test]
    public async Task WhileIdentityIsAway_OnlyAnAdminsSpeakers_AreUnavailable()
    {
        _factory.Identity.Answers(HttpStatusCode.ServiceUnavailable);
        using HttpClient admin = Client(_admin);
        using HttpClient a = Client(_speakerA);

        using HttpResponseMessage list = await admin.GetAsync("/api/conference/presentations/speakers");
        using HttpResponseMessage upload = await admin.PostAsJsonAsync("/api/conference/presentations/uploads", new { speakerId = _speakerBId, fileName = "talk.pdf", pageCount = 1 });
        JsonElement own = await UploadAsync(a, 1);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            Assert.That(await CodeAsync(list), Is.EqualTo("Speakers.Unavailable"));
            Assert.That(upload.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            Assert.That(await CodeAsync(upload), Is.EqualTo("Speakers.Unavailable"));
            Assert.That(own.GetProperty("ownerName").GetString(), Is.EqualTo("speaker-a Tester"));
        });
    }

    // Feature 018: presentations survive a restart (US1, quickstart §2).

    [Test]
    public async Task AfterARestart_ThePresentationsAreBack_AndCanBeShown()
    {
        JsonElement fromA;
        JsonElement forB;
        using (HttpClient a = Client(_speakerA))
        using (HttpClient admin = Client(_admin))
        {
            fromA = await UploadAsync(a, 3);
            forB = await UploadAsync(admin, 2, _speakerBId);
        }

        // The same bucket, a new API: as after a deploy or a restart on Render.
        InMemoryObjectStorage bucket = _factory.Storage;
        _factory.Dispose();
        _factory = new EndpointsApiFactory { Storage = bucket };

        using HttpClient afterA = Client(_speakerA);
        using HttpClient afterAdmin = Client(_admin);
        string id = fromA.GetProperty("id").GetString()!;
        JsonElement aList = await JsonAsync(await afterA.GetAsync("/api/conference/presentations"));
        JsonElement adminList = await JsonAsync(await afterAdmin.GetAsync("/api/conference/presentations"));
        using HttpResponseMessage page = await afterA.GetAsync($"/api/conference/presentations/{id}/pages/2");
        byte[] pageBytes = await page.Content.ReadAsByteArrayAsync();
        JsonElement shown = await JsonAsync(await afterA.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 3 }));

        Assert.Multiple(() =>
        {
            // Id, owner, name, file, page count, size, upload time and "by an Admin": the whole record, unchanged.
            Assert.That(aList.EnumerateArray().Single().GetRawText(), Is.EqualTo(fromA.GetRawText()));
            Assert.That(
                adminList.EnumerateArray().Select(item => item.GetRawText()),
                Is.EquivalentTo(new[] { fromA.GetRawText(), forB.GetRawText() }));
            Assert.That(forB.GetProperty("uploadedByAdmin").GetBoolean(), Is.True);
            Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(pageBytes, Is.EqualTo(Page(2)));
            Assert.That(shown.GetProperty("current").GetProperty("pageNumber").GetInt32(), Is.EqualTo(3));
        });
    }

    // Feature 018, User Story 2: a talk carries on through a restart (quickstart §3).

    /// <summary>Stops this API (its writer saves what's pending, as on Render's stop signal) and starts another on the same bucket.</summary>
    private void Restart()
    {
        InMemoryObjectStorage bucket = _factory.Storage;
        _factory.Dispose();
        _factory = new EndpointsApiFactory { Storage = bucket };
    }

    [Test]
    public async Task AfterARestartMidTalk_TheSamePageIsOnScreen_InANewInstance()
    {
        JsonElement before;
        string id;
        using (HttpClient a = Client(_speakerA))
        {
            id = (await UploadAsync(a, 4)).GetProperty("id").GetString()!;
            await JsonAsync(await a.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 2 }));
            before = await JsonAsync(await a.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 3 }));
        }

        Restart();
        using HttpClient afterA = Client(_speakerA);
        JsonElement after = await JsonAsync(await afterA.GetAsync("/api/conference/presentations/screen"));

        Assert.Multiple(() =>
        {
            Assert.That(after.GetProperty("current").GetProperty("presentationId").GetString(), Is.EqualTo(id));
            Assert.That(after.GetProperty("current").GetProperty("pageNumber").GetInt32(), Is.EqualTo(3));
            Assert.That(after.GetProperty("current").GetRawText(), Is.EqualTo(before.GetProperty("current").GetRawText()));
            Assert.That(after.GetProperty("instanceId").GetString(), Is.Not.EqualTo(before.GetProperty("instanceId").GetString()));
            Assert.That(after.GetProperty("revision").GetInt64(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task AStoppedTalk_IsStillStoppedAfterARestart()
    {
        using (HttpClient a = Client(_speakerA))
        {
            string id = (await UploadAsync(a, 4)).GetProperty("id").GetString()!;
            await JsonAsync(await a.PutAsJsonAsync("/api/conference/presentations/screen", new { presentationId = id, pageNumber = 3 }));
            await JsonAsync(await a.DeleteAsync("/api/conference/presentations/screen"));
        }

        Restart();
        using HttpClient afterA = Client(_speakerA);
        JsonElement after = await JsonAsync(await afterA.GetAsync("/api/conference/presentations/screen"));

        Assert.That(after.GetProperty("current").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    [Test]
    public async Task APageStorageRefuses_Is503StorageUnavailable_AndTheEarlierPresentationStays()
    {
        FailingUploadsStorage storage = new(new InMemoryObjectStorage(TimeProvider.System));
        _factory.Dispose();
        _factory = new EndpointsApiFactory { ConfigureServices = services => services.Replace(ServiceDescriptor.Singleton<IObjectStorage>(storage)) };
        using HttpClient a = Client(_speakerA);
        JsonElement earlier = await UploadAsync(a, 1);
        string uploadId = await StartAsync(a, 2);

        storage.FailUploads = true;
        using HttpResponseMessage refused = await a.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/1", Picture(Page(1)));
        storage.FailUploads = false;
        JsonElement list = await JsonAsync(await a.GetAsync("/api/conference/presentations"));

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            Assert.That(await CodeAsync(refused), Is.EqualTo("Presentation.StorageUnavailable"));
            Assert.That(list.EnumerateArray().Single().GetRawText(), Is.EqualTo(earlier.GetRawText()));
        });
    }

    /// <summary>A bucket whose upload pages can be made to fail, as when R2 refuses a write.</summary>
    private sealed class FailingUploadsStorage(InMemoryObjectStorage inner) : IObjectStorage
    {
        public bool FailUploads { get; set; }

        public Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken) =>
            FailUploads && key.StartsWith(PresentationKeys.UploadsPrefix, StringComparison.Ordinal)
                ? throw new ObjectStorageException("put", key)
                : inner.PutAsync(key, content, contentType, cancellationToken);

        public Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken) => inner.GetAsync(key, cancellationToken);

        public Task CopyAsync(string sourceKey, string targetKey, CancellationToken cancellationToken) =>
            inner.CopyAsync(sourceKey, targetKey, cancellationToken);

        public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken) => inner.DeleteAsync(keys, cancellationToken);

        public Task<IReadOnlyList<StoredKey>> ListAsync(string prefix, CancellationToken cancellationToken) => inner.ListAsync(prefix, cancellationToken);
    }
}
