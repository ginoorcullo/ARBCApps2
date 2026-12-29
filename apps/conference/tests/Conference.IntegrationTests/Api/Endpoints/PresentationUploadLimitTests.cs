using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Api.RateLimiting;
using Conference.Domain.References;
using Shared.Api;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>
/// Page size limits from settings (analysis U1), the server's checks on what it receives (FR-010a), and uploads never
/// counting towards the guests' question limits (FR-022, SC-008). Runs against the test database: starting an upload
/// looks up the Speaker, and the guest questions are stored.
/// </summary>
public class PresentationUploadLimitTests
{
    private const string Password = "correct horse battery";
    private const string Network = "203.0.113.20";

    private static ByteArrayContent Picture(byte[] bytes, string contentType = "image/jpeg")
    {
        ByteArrayContent content = new(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return content;
    }

    private static byte[] Jpeg(int size)
    {
        byte[] bytes = new byte[size];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        return bytes;
    }

    private static async Task<(LimitedApiFactory Factory, HttpClient Speaker)> StartAsync(
        long maxBytesPerPage = 4_194_304,
        int perNetwork = 100_000)
    {
        LimitedApiFactory factory = new(maxBytesPerPage, perNetwork);
        await factory.ResetDatabaseAsync();
        await factory.SeedUserAsync("limit-speaker", Password, AccessId.Speaker);
        HttpClient speaker = factory.CreateClient();
        EndpointsApiFactory.UseToken(speaker, (await EndpointsApiFactory.LoginAsync(speaker, "limit-speaker", Password)).AccessToken);
        return (factory, speaker);
    }

    private static async Task<string> StartUploadAsync(HttpClient client, int pageCount)
    {
        using HttpResponseMessage started = await client.PostAsJsonAsync("/api/conference/presentations/uploads", new { fileName = "talk.pdf", pageCount });
        Assert.That(started.StatusCode, Is.EqualTo(HttpStatusCode.Created), await started.Content.ReadAsStringAsync());
        using JsonDocument body = JsonDocument.Parse(await started.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("uploadId").GetString()!;
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response)
    {
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.TryGetProperty("code", out JsonElement code) ? code.GetString() : null;
    }

    [Test]
    public async Task APageOneByteOverTheLimit_IsPageTooLarge()
    {
        (LimitedApiFactory factory, HttpClient speaker) = await StartAsync();
        using (factory)
        using (speaker)
        {
            string uploadId = await StartUploadAsync(speaker, 1);

            using HttpResponseMessage put = await speaker.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/1", Picture(Jpeg(4_194_305)));

            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await CodeAsync(put), Is.EqualTo("Presentation.PageTooLarge"));
        }
    }

    [Test]
    public async Task TheSettingIsUsed_ALargerLimitAcceptsALargerPage()
    {
        (LimitedApiFactory factory, HttpClient speaker) = await StartAsync(maxBytesPerPage: 5_242_880);
        using (factory)
        using (speaker)
        {
            string uploadId = await StartUploadAsync(speaker, 1);

            using HttpResponseMessage put = await speaker.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/1", Picture(Jpeg(4_718_592)));

            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), await put.Content.ReadAsStringAsync());
        }
    }

    [Test]
    public async Task PdfBytesLabelledAsJpeg_IsPageNotPicture()
    {
        (LimitedApiFactory factory, HttpClient speaker) = await StartAsync();
        using (factory)
        using (speaker)
        {
            string uploadId = await StartUploadAsync(speaker, 1);

            using HttpResponseMessage put = await speaker.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/1", Picture("%PDF-1.7 not a picture"u8.ToArray()));

            Assert.That(put.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(await CodeAsync(put), Is.EqualTo("Presentation.PageNotPicture"));
        }
    }

    // A body without Content-Length is refused by RawBody (RawBodyTests). It can't be sent through the in-memory test
    // server, which works out a length even for a chunked body.

    [Test]
    public async Task Uploads_DontCountTowardsTheGuestLimit()
    {
        (LimitedApiFactory factory, HttpClient speaker) = await StartAsync(perNetwork: 2);
        using (factory)
        using (speaker)
        {
            speaker.DefaultRequestHeaders.Add(ForwardedHeadersSetup.ClientAddressHeader, Network);
            string uploadId = await StartUploadAsync(speaker, 10);
            List<HttpStatusCode> pages = [];
            for (int number = 1; number <= 10; number++)
            {
                using HttpResponseMessage put = await speaker.PutAsync($"/api/conference/presentations/uploads/{uploadId}/pages/{number}", Picture(Jpeg(1024)));
                pages.Add(put.StatusCode);
            }

            using HttpClient guest = factory.CreateClient();
            HttpStatusCode first = await SubmitAsync(guest, "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
            HttpStatusCode second = await SubmitAsync(guest, "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");

            Assert.Multiple(() =>
            {
                Assert.That(pages, Is.All.EqualTo(HttpStatusCode.NoContent));
                Assert.That(first, Is.EqualTo(HttpStatusCode.Created), "the network's allowance is untouched by the uploads");
                Assert.That(second, Is.EqualTo(HttpStatusCode.Created));
            });
        }
    }

    private static async Task<HttpStatusCode> SubmitAsync(HttpClient guest, string guestId)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, "/api/conference/questions")
        {
            Content = JsonContent.Create(new { question = "Are the slides online?" }),
        };
        request.Headers.Add(ForwardedHeadersSetup.ClientAddressHeader, Network);
        request.Headers.Add(QuestionSubmitLimiter.GuestIdHeader, guestId);
        using HttpResponseMessage response = await guest.SendAsync(request);
        return response.StatusCode;
    }

    /// <summary>An API with chosen page and network limits.</summary>
    private sealed class LimitedApiFactory(long maxBytesPerPage, int perNetwork) : EndpointsApiFactory
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                settings["Presentations:MaxBytesPerPage"] = maxBytesPerPage.ToString();
                settings["QuestionSubmitLimits:PerNetworkPermitLimit"] = perNetwork.ToString();
                return settings;
            }
        }
    }
}
