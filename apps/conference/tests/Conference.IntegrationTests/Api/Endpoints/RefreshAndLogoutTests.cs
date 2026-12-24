using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>User Story 3 end to end: stay signed in, and sign out (quickstart.md rows 9–11).</summary>
public class RefreshAndLogoutTests
{
    private const string Password = "correct horse battery";
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _client = null!;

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
        await _factory.SeedUserAsync("ana", Password);
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/conference/auth/refresh-token", new { refreshToken });

    private Task<HttpResponseMessage> LogoutAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/conference/auth/logout", new { refreshToken });

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<(TestTokens Tokens, DateTimeOffset SessionEnd)> LoginAsync()
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/conference/auth/login", new { login = "ana", password = Password });
        JsonElement body = await BodyAsync(response);
        TestTokens tokens = new(body.GetProperty("accessToken").GetString()!, body.GetProperty("refreshToken").GetString()!);
        return (tokens, body.GetProperty("refreshTokenExpiresAt").GetDateTimeOffset());
    }

    [Test]
    public async Task Refresh_ReturnsNewPair_WithTheSameSessionEnd()
    {
        (TestTokens tokens, DateTimeOffset sessionEnd) = await LoginAsync();

        using HttpResponseMessage response = await RefreshAsync(tokens.RefreshToken);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("refreshToken").GetString(), Is.Not.EqualTo(tokens.RefreshToken));
            Assert.That(body.GetProperty("accessToken").GetString(), Is.Not.Empty);
            Assert.That(body.GetProperty("refreshTokenExpiresAt").GetDateTimeOffset(), Is.EqualTo(sessionEnd));
        });
    }

    [Test]
    public async Task ReusingTheOldToken_EndsTheSession_SoTheNewTokenFailsToo()
    {
        (TestTokens tokens, _) = await LoginAsync();
        using HttpResponseMessage refreshed = await RefreshAsync(tokens.RefreshToken);
        string newToken = (await BodyAsync(refreshed)).GetProperty("refreshToken").GetString()!;

        using HttpResponseMessage reuse = await RefreshAsync(tokens.RefreshToken);
        using HttpResponseMessage afterReuse = await RefreshAsync(newToken);

        JsonElement reuseBody = await BodyAsync(reuse);
        Assert.Multiple(() =>
        {
            Assert.That(reuse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(reuseBody.GetProperty("code").GetString(), Is.EqualTo("Auth.InvalidRefreshToken"));
            Assert.That(afterReuse.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    [Test]
    public async Task Logout_Returns204_ThenRefreshIsRefused_AndLogoutAgainIs204()
    {
        (TestTokens tokens, _) = await LoginAsync();

        using HttpResponseMessage logout = await LogoutAsync(tokens.RefreshToken);
        using HttpResponseMessage refresh = await RefreshAsync(tokens.RefreshToken);
        using HttpResponseMessage logoutAgain = await LogoutAsync(tokens.RefreshToken);

        Assert.Multiple(() =>
        {
            Assert.That(logout.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(refresh.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(logoutAgain.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }

    [Test]
    public async Task Logout_WithUnknownToken_Returns204()
    {
        using HttpResponseMessage response = await LogoutAsync("never-issued");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    // A field left out entirely (not just empty) must give the contract's 400: camelCase field and our code.
    // Login is included because every request record shares the rule.
    [TestCase("/api/conference/auth/refresh-token", "refreshToken")]
    [TestCase("/api/conference/auth/logout", "refreshToken")]
    [TestCase("/api/conference/auth/login", "login")]
    public async Task MissingField_Returns400WithFieldError(string path, string field)
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync(path, new { });

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Validation.Failed"));
            Assert.That(body.GetProperty("errors").TryGetProperty(field, out _), Is.True);
        });
    }
}
