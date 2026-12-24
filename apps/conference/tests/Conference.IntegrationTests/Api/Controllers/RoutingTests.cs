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

    [Test]
    public async Task UnknownPath_ReturnsNotFound()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/conference/does-not-exist");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task UnsupportedMethod_ReturnsMethodNotAllowed()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/conference/auth/login");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
    }
}
