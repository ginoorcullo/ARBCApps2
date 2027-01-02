using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Conference.IntegrationTests.Api.Cors;

/// <summary>
/// How the API answers browsers on other sites (feature 006 FR-006 to FR-008, contracts/cors.md). Preflights are
/// answered by the CORS middleware before any controller runs, so no database is needed.
/// </summary>
public class CorsTests
{
    private ApiFactory _factory = null!; // set in SetUp, before every test
    private HttpClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _factory = new ApiFactory();
        _client = _factory.CreateClient();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Preflight_FromAllowedOrigin_IsAllowed()
    {
        HttpResponseMessage response = await _client.SendAsync(Preflight(ApiFactory.TestOrigin, "GET", "authorization"));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(Header(response, "Access-Control-Allow-Origin"), Is.EqualTo(ApiFactory.TestOrigin));
            Assert.That(Header(response, "Access-Control-Allow-Headers"), Does.Contain("authorization").IgnoreCase);
            Assert.That(Header(response, "Access-Control-Max-Age"), Is.EqualTo("600"));
            Assert.That(response.Headers.Contains("Access-Control-Allow-Credentials"), Is.False);
        });
    }

    [Test]
    public async Task Preflight_RequestingGuestIdHeader_IsAllowed()
    {
        HttpRequestMessage request = Preflight(ApiFactory.TestOrigin, "POST", "content-type,x-guest-id", "/api/conference/questions");

        HttpResponseMessage response = await _client.SendAsync(request);

        // The guest page sends X-Guest-Id with each question (feature 007, research R5).
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(Header(response, "Access-Control-Allow-Headers"), Does.Contain("x-guest-id").IgnoreCase);
        });
    }

    [Test]
    public async Task Preflight_FromOtherOrigin_GetsNoAllowHeaders()
    {
        HttpResponseMessage response = await _client.SendAsync(Preflight("https://evil.example", "GET", "authorization"));

        Assert.That(response.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
    }

    [Test]
    public async Task Preflight_ForMethodNotUsed_IsNotAllowed()
    {
        HttpResponseMessage response = await _client.SendAsync(Preflight(ApiFactory.TestOrigin, "PATCH", null));

        // Either no allow headers at all, or a method list without PATCH.
        Assert.That(Header(response, "Access-Control-Allow-Methods") ?? string.Empty, Does.Not.Contain("PATCH"));
    }

    [Test]
    public async Task Preflight_ForDelete_IsAllowed()
    {
        // Cancel an upload, remove a presentation, stop presenting (feature 016, research R11).
        HttpResponseMessage response = await _client.SendAsync(Preflight(ApiFactory.TestOrigin, "DELETE", "authorization", "/api/conference/presentations/screen"));

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(Header(response, "Access-Control-Allow-Methods"), Does.Contain("DELETE"));
        });
    }

    [Test]
    public async Task ActualRequest_FromAllowedOrigin_EchoesTheOrigin()
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", ApiFactory.TestOrigin);

        HttpResponseMessage response = await _client.SendAsync(request);

        // No Vary assertion: ASP.NET Core adds "Vary: Origin" only when more than one origin is allowed, because with
        // one origin the Access-Control-Allow-Origin value never changes (contracts/cors.md).
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(Header(response, "Access-Control-Allow-Origin"), Is.EqualTo(ApiFactory.TestOrigin));
        });
    }

    /// <summary>
    /// The pipeline must answer a preflight before <c>UseHttpsRedirection</c> sees it, because browsers refuse a
    /// redirected preflight. The test server has no HTTPS port, so redirection is switched on here with
    /// <c>https_port</c>, and the control request proves it is active.
    /// </summary>
    [Test]
    public async Task Preflight_OverHttp_IsAnsweredNotRedirected()
    {
        using RedirectingApiFactory factory = new();
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        HttpResponseMessage control = await client.GetAsync("/health");
        HttpResponseMessage preflight = await client.SendAsync(Preflight(ApiFactory.TestOrigin, "GET", "authorization"));

        Assert.Multiple(() =>
        {
            Assert.That(control.StatusCode, Is.EqualTo(HttpStatusCode.TemporaryRedirect), "Redirection must be active.");
            Assert.That(control.Headers.Location?.ToString(), Does.StartWith("https://"));
            Assert.That(preflight.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(Header(preflight, "Access-Control-Allow-Origin"), Is.EqualTo(ApiFactory.TestOrigin));
        });
    }

    private static HttpRequestMessage Preflight(string origin, string method, string? headers, string path = "/api/conference/questions")
    {
        HttpRequestMessage request = new(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        if (headers is not null)
        {
            request.Headers.Add("Access-Control-Request-Headers", headers);
        }

        return request;
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? string.Join(",", values) : null;

    /// <summary>An <see cref="ApiFactory"/> with an HTTPS port, so <c>UseHttpsRedirection</c> redirects plain HTTP.</summary>
    private sealed class RedirectingApiFactory : ApiFactory
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                settings["https_port"] = "443";
                return settings;
            }
        }
    }
}
