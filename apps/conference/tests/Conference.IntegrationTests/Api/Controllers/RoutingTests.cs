using System.Net;

namespace Conference.IntegrationTests.Api.Controllers;

/// <summary>
/// Verifies the framework's "not found" and "method not allowed" behavior for the API.
/// </summary>
public class RoutingTests
{
    private ApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task WeatherForecast_IsNoLongerAvailable()
    {
        using HttpResponseMessage response = await _client.GetAsync("/weatherforecast");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>Signing in belongs to identity (identity feature 001, FR-030).</summary>
    [TestCase("POST", "login")]
    [TestCase("POST", "refresh-token")]
    [TestCase("POST", "logout")]
    [TestCase("GET", "me")]
    [TestCase("POST", "change-password")]
    [TestCase("POST", "forgot-password")]
    [TestCase("POST", "reset-password")]
    [TestCase("POST", "signup")]
    public async Task OldSignInAddresses_ReturnNotFound(string method, string action)
    {
        using HttpRequestMessage request = new(new HttpMethod(method), $"/api/conference/auth/{action}");

        using HttpResponseMessage response = await _client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task UnknownPath_ReturnsNotFound()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/conference/does-not-exist");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task UnsupportedMethod_ReturnsMethodNotAllowed()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/conference/presentations/uploads");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
    }
}
