using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Api.RateLimiting;
using Conference.Application.Questions;
using Conference.Application.Questions.GetQuestion;
using Conference.Application.Questions.SubmitQuestion;
using Conference.Domain.References;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shared.Api;
using Shared.Domain;

namespace Conference.IntegrationTests.Api.RateLimiting;

/// <summary>
/// The flood limit on <c>POST /api/conference/questions</c> (feature 007, contracts/question-submit-limits.md). A fake
/// <see cref="ISender"/> answers the commands, so allowed requests need no database and no Docker. The client address
/// comes from <c>CF-Connecting-IP</c>, as on Render, which also proves forwarded headers work.
/// </summary>
public class QuestionSubmitLimitTests
{
    private const string GuestA = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
    private const string GuestB = "bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb";
    private const string GuestC = "cccccccc-cccc-4ccc-8ccc-cccccccccccc";
    private const string GuestD = "dddddddd-dddd-4ddd-8ddd-dddddddddddd";
    private const string Network = "203.0.113.10";

    private LimitApiFactory _factory = null!; // set in SetUp, before every test
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        // A new factory per test: the limiter's counters live in memory and must not leak between tests.
        _factory = new LimitApiFactory(perGuest: 2, perNetwork: 4, windowSeconds: 60);
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task ThirdSendFromSameGuest_IsRefusedWithProblemDetails()
    {
        HttpStatusCode first = await SubmitAsync(GuestA);
        HttpStatusCode second = await SubmitAsync(GuestA);
        using HttpResponseMessage third = await SendSubmitAsync(_client, GuestA, Network);

        string body = await third.Content.ReadAsStringAsync();
        using JsonDocument problem = JsonDocument.Parse(body);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(second, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(third.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(third.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"));
            Assert.That(problem.RootElement.GetProperty("code").GetString(), Is.EqualTo("Question.TooManySubmissions"));
            Assert.That(problem.RootElement.GetProperty("status").GetInt32(), Is.EqualTo(429));
            Assert.That(problem.RootElement.TryGetProperty("traceId", out _), Is.True);
            // One segment of the 60 s window (6 segments): the sliding window reports no time of its own.
            Assert.That(third.Headers.RetryAfter?.Delta, Is.EqualTo(TimeSpan.FromSeconds(10)), "Retry-After must be set.");
        });
    }

    [Test]
    public async Task OtherGuestsOnSameNetwork_PassUntilNetworkCeiling()
    {
        HttpStatusCode[] allowed =
        [
            await SubmitAsync(GuestA),
            await SubmitAsync(GuestA),
            await SubmitAsync(GuestB),
            await SubmitAsync(GuestB),
        ];
        HttpStatusCode overCeiling = await SubmitAsync(GuestC);

        Assert.Multiple(() =>
        {
            Assert.That(allowed, Is.All.EqualTo(HttpStatusCode.Created));
            Assert.That(overCeiling, Is.EqualTo(HttpStatusCode.TooManyRequests));
        });
    }

    [Test]
    public async Task DifferentNetworks_AreCountedSeparately()
    {
        await SubmitAsync(GuestA);
        await SubmitAsync(GuestA);

        HttpStatusCode refusedHere = await SubmitAsync(GuestA);
        HttpStatusCode elsewhere = await SubmitAsync(GuestA, "198.51.100.20");

        Assert.Multiple(() =>
        {
            Assert.That(refusedHere, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(elsewhere, Is.EqualTo(HttpStatusCode.Created), "The same id on another network is another guest.");
        });
    }

    [Test]
    public async Task RefusedByGuestLimit_DoesNotUseNetworkCeiling()
    {
        HttpStatusCode[] guestA = new HttpStatusCode[5];
        for (int i = 0; i < guestA.Length; i++)
        {
            guestA[i] = await SubmitAsync(GuestA);
        }

        HttpStatusCode guestB = await SubmitAsync(GuestB);
        HttpStatusCode guestC = await SubmitAsync(GuestC);
        HttpStatusCode guestD = await SubmitAsync(GuestD);

        // A's three refused sends never reached the network limit, so B and C still fit under the ceiling of 4.
        // If the limits were checked network-first, B or C would already be refused.
        Assert.Multiple(() =>
        {
            Assert.That(guestA[..2], Is.All.EqualTo(HttpStatusCode.Created));
            Assert.That(guestA[2..], Is.All.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(guestB, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(guestC, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(guestD, Is.EqualTo(HttpStatusCode.TooManyRequests));
        });
    }

    [Test]
    public async Task MissingOrInvalidGuestId_SharesTheStrictBucket()
    {
        HttpStatusCode missing = await SubmitAsync(guestId: null);
        HttpStatusCode invalid = await SubmitAsync("not-a-guid");
        HttpStatusCode third = await SubmitAsync(guestId: null);

        Assert.Multiple(() =>
        {
            Assert.That(missing, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(invalid, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(third, Is.EqualTo(HttpStatusCode.TooManyRequests));
        });
    }

    [Test]
    public async Task Ipv6AddressesInOne64_ShareANetwork()
    {
        HttpStatusCode[] allowed =
        [
            await SubmitAsync(GuestA, "2001:db8:1:1::1"),
            await SubmitAsync(GuestB, "2001:db8:1:1::2"),
            await SubmitAsync(GuestC, "2001:db8:1:1::3"),
            await SubmitAsync(GuestD, "2001:db8:1:1:ffff::4"),
        ];
        HttpStatusCode overCeiling = await SubmitAsync(GuestA, "2001:db8:1:1::5");
        HttpStatusCode otherPrefix = await SubmitAsync(GuestA, "2001:db8:1:2::1");

        Assert.Multiple(() =>
        {
            Assert.That(allowed, Is.All.EqualTo(HttpStatusCode.Created));
            Assert.That(overCeiling, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(otherPrefix, Is.EqualTo(HttpStatusCode.Created));
        });
    }

    [Test]
    public async Task RenderHeaderLayout_GuestsBehindOneInternalProxy_AreCountedByTheirOwnAddress()
    {
        // The headers Render delivers (measured 2026-11-21): X-Forwarded-For ends with Render's internal proxy, which
        // many guests share. Before the fix, that right-most entry was taken as the guest's address.
        const string InternalProxy = "10.28.151.26";
        const string OtherGuestNetwork = "198.51.100.20";

        HttpStatusCode[] fillsCeiling =
        [
            await SubmitThroughRenderAsync(GuestA, Network, InternalProxy),
            await SubmitThroughRenderAsync(GuestA, Network, InternalProxy),
            await SubmitThroughRenderAsync(GuestB, Network, InternalProxy),
            await SubmitThroughRenderAsync(GuestB, Network, InternalProxy),
        ];
        HttpStatusCode sameNetwork = await SubmitThroughRenderAsync(GuestC, Network, InternalProxy);
        HttpStatusCode otherNetworkSameProxy = await SubmitThroughRenderAsync(GuestC, OtherGuestNetwork, InternalProxy);

        Assert.Multiple(() =>
        {
            Assert.That(fillsCeiling, Is.All.EqualTo(HttpStatusCode.Created));
            Assert.That(sameNetwork, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(otherNetworkSameProxy, Is.EqualTo(HttpStatusCode.Created),
                "Another network behind the same internal proxy is another guest network.");
        });
    }

    [Test]
    public async Task ClientWrittenForwardedFor_IsIgnored()
    {
        await SubmitAsync(GuestA);
        await SubmitAsync(GuestA);

        // A guest can write X-Forwarded-For themselves; only CF-Connecting-IP (set by Cloudflare) counts.
        using HttpRequestMessage request = SubmitRequest(GuestA, Network);
        request.Headers.Add("X-Forwarded-For", "198.51.100.7");
        using HttpResponseMessage response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    [Test]
    public async Task OtherEndpoints_AreNotLimited()
    {
        List<HttpStatusCode> health = [];
        List<HttpStatusCode> hostReads = [];
        string hostToken = TestHubTokens.Issue(AccessId.Host);
        for (int i = 0; i < 5; i++)
        {
            using HttpRequestMessage healthRequest = new(HttpMethod.Get, "/health");
            healthRequest.Headers.Add(ForwardedHeadersSetup.ClientAddressHeader, Network);
            using HttpResponseMessage healthResponse = await _client.SendAsync(healthRequest);
            health.Add(healthResponse.StatusCode);

            using HttpRequestMessage hostRequest = new(HttpMethod.Get, "/api/conference/questions/1");
            hostRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", hostToken);
            hostRequest.Headers.Add(ForwardedHeadersSetup.ClientAddressHeader, Network);
            using HttpResponseMessage hostResponse = await _client.SendAsync(hostRequest);
            hostReads.Add(hostResponse.StatusCode);
        }

        // A Host on the same network as the guests is never locked out by the guest limit (FR-019).
        Assert.Multiple(() =>
        {
            Assert.That(health, Is.All.EqualTo(HttpStatusCode.OK));
            Assert.That(hostReads, Is.All.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task RefusedSend_FromAllowedOrigin_HasCorsHeader()
    {
        await SubmitAsync(GuestA);
        await SubmitAsync(GuestA);

        using HttpRequestMessage request = SubmitRequest(GuestA, Network);
        request.Headers.Add("Origin", ApiFactory.TestOrigin);
        using HttpResponseMessage response = await _client.SendAsync(request);

        // Without CORS headers the browser hides the 429, and the page would say "can't reach the server".
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(
                response.Headers.TryGetValues("Access-Control-Allow-Origin", out IEnumerable<string>? origins) ? origins.Single() : null,
                Is.EqualTo(ApiFactory.TestOrigin));
        });
    }

    [Test]
    public async Task FiftyGuestsOnOneNetwork_WithDefaultLimits_AreAllAccepted()
    {
        (int perGuest, int perNetwork, int windowSeconds) = ShippedDefaults();
        using LimitApiFactory factory = new(perGuest, perNetwork, windowSeconds);
        using HttpClient client = factory.CreateClient();

        // 50 phones behind one venue Wi-Fi (or one carrier address), all sending at the same moment (FR-017, SC-006).
        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 50).Select(_ => SendSubmitAsync(client, Guid.NewGuid().ToString(), Network)));
        HttpStatusCode[] statuses = responses.Select(response => response.StatusCode).ToArray();
        foreach (HttpResponseMessage response in responses)
        {
            response.Dispose();
        }

        Assert.That(statuses, Is.All.EqualTo(HttpStatusCode.Created));
    }

    [TestCase(null, QuestionSubmitLimiter.UnknownNetwork)]
    [TestCase("203.0.113.10", "203.0.113.10")]
    [TestCase("::ffff:203.0.113.10", "203.0.113.10")]
    [TestCase("2001:db8:1:1:aaaa:bbbb:cccc:dddd", "2001:db8:1:1::/64")]
    public void NetworkKey_GroupsAddresses(string? address, string expected)
    {
        IPAddress? parsed = address is null ? null : IPAddress.Parse(address);

        Assert.That(QuestionSubmitLimiter.NetworkKey(parsed), Is.EqualTo(expected));
    }

    [TestCase("AAAAAAAAAAAA4AAA8AAAAAAAAAAAAAAA", "net|aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa")]
    [TestCase("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa", "net|aaaaaaaaaaaa4aaa8aaaaaaaaaaaaaaa")]
    [TestCase("not-a-guid", "net|none")]
    [TestCase("", "net|none")]
    [TestCase(null, "net|none")]
    public void GuestKey_NormalisesTheId(string? header, string expected)
    {
        Assert.That(QuestionSubmitLimiter.GuestKey("net", header), Is.EqualTo(expected));
    }

    private async Task<HttpStatusCode> SubmitAsync(string? guestId, string clientAddress = Network)
    {
        using HttpResponseMessage response = await SendSubmitAsync(_client, guestId, clientAddress);
        return response.StatusCode;
    }

    /// <summary>Sends with the full header set Render delivers: Cloudflare's header plus the three-hop X-Forwarded-For.</summary>
    private async Task<HttpStatusCode> SubmitThroughRenderAsync(string guestId, string clientAddress, string internalProxy)
    {
        using HttpRequestMessage request = SubmitRequest(guestId, clientAddress);
        request.Headers.Add("X-Forwarded-For", $"{clientAddress}, 104.22.222.10, {internalProxy}");
        request.Headers.Add("X-Forwarded-Proto", "https");
        using HttpResponseMessage response = await _client.SendAsync(request);
        return response.StatusCode;
    }

    private static async Task<HttpResponseMessage> SendSubmitAsync(HttpClient client, string? guestId, string clientAddress)
    {
        using HttpRequestMessage request = SubmitRequest(guestId, clientAddress);
        return await client.SendAsync(request);
    }

    private static HttpRequestMessage SubmitRequest(string? guestId, string clientAddress)
    {
        HttpRequestMessage request = new(HttpMethod.Post, "/api/conference/questions")
        {
            Content = JsonContent.Create(new { question = "How do I deploy?", askedBy = (string?)null }),
        };
        request.Headers.Add(ForwardedHeadersSetup.ClientAddressHeader, clientAddress);
        if (guestId is not null)
        {
            request.Headers.Add(QuestionSubmitLimiter.GuestIdHeader, guestId);
        }

        return request;
    }

    /// <summary>The limits shipped in <c>appsettings.json</c>, read from the file so a change to them is tested too.</summary>
    private static (int PerGuest, int PerNetwork, int WindowSeconds) ShippedDefaults()
    {
        DirectoryInfo? directory = new(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ARBCApps2.sln")))
        {
            directory = directory.Parent;
        }

        Assert.That(directory, Is.Not.Null, "Could not find the repo root (ARBCApps2.sln).");

        // Non-null here: the Assert above stops the test otherwise.
        string path = Path.Combine(directory!.FullName, "apps", "conference", "Conference.Api", "appsettings.json");
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement limits = settings.RootElement.GetProperty(QuestionSubmitLimitOptions.SectionName);
        return (
            limits.GetProperty(nameof(QuestionSubmitLimitOptions.PerGuestPermitLimit)).GetInt32(),
            limits.GetProperty(nameof(QuestionSubmitLimitOptions.PerNetworkPermitLimit)).GetInt32(),
            limits.GetProperty(nameof(QuestionSubmitLimitOptions.WindowSeconds)).GetInt32());
    }

    /// <summary>An <see cref="ApiFactory"/> with chosen submit limits and a fake <see cref="ISender"/>.</summary>
    private sealed class LimitApiFactory(int perGuest, int perNetwork, int windowSeconds) : ApiFactory
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                settings["QuestionSubmitLimits:PerGuestPermitLimit"] = perGuest.ToString();
                settings["QuestionSubmitLimits:PerNetworkPermitLimit"] = perNetwork.ToString();
                settings["QuestionSubmitLimits:WindowSeconds"] = windowSeconds.ToString();
                return settings;
            }
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ISender>();
                services.AddSingleton<ISender, FakeSender>();
            });
        }
    }

    /// <summary>
    /// Answers the two requests these tests send, without handlers or a database: a submitted question is created,
    /// and every question that is asked for exists. Hand-written, because the project has no mocking package.
    /// </summary>
    private sealed class FakeSender : ISender
    {
        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            object response = request switch
            {
                SubmitQuestionCommand command => Result.Success(
                    new QuestionDto(1, command.Question, command.AskedBy, command.Church, "Waiting", DateTime.UtcNow, null)),
                GetQuestionQuery query => Result.Success(
                    new QuestionDto(query.Id, "Is it there?", null, null, "Waiting", DateTime.UtcNow, null)),
                _ => throw new InvalidOperationException($"FakeSender has no answer for {request.GetType().Name}."),
            };
            return Task.FromResult((TResponse)response);
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default)
            where TRequest : IRequest =>
            throw new InvalidOperationException($"FakeSender has no answer for {typeof(TRequest).Name}.");

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException($"FakeSender has no answer for {request.GetType().Name}.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
