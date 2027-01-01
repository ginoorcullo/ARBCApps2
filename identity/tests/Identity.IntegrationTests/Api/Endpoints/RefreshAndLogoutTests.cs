using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Application.Abstractions.Persistence;
using Identity.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Shared.Domain;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>End to end: stay signed in, and sign out.</summary>
public class RefreshAndLogoutTests
{
    private const string Password = "correct horse battery";
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _client = null!;
    private Guid _anaId;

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
        _anaId = await _factory.SeedUserAsync("ana", Password, ("conference", "Host"));
    }

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/identity/auth/refresh-token", new { refreshToken });

    private Task<HttpResponseMessage> LogoutAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/identity/auth/logout", new { refreshToken });

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<(TestTokens Tokens, DateTimeOffset SessionEnd)> LoginAsync()
    {
        using HttpResponseMessage response = await _client.PostAsJsonAsync("/api/identity/auth/login", new { login = "ana", password = Password });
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
    public async Task Refresh_ReadsTheRolesAgain()
    {
        (TestTokens tokens, _) = await LoginAsync();
        await _factory.GiveRolesAsync(_anaId, ("conference", "Speaker"), ("hub", "Admin"));

        using HttpResponseMessage response = await RefreshAsync(tokens.RefreshToken);

        JsonWebToken jwt = new((await BodyAsync(response)).GetProperty("accessToken").GetString()!);
        Assert.Multiple(() =>
        {
            Assert.That(jwt.GetClaim("role.conference").Value, Is.EqualTo("Speaker"));
            Assert.That(jwt.GetClaim("role.hub").Value, Is.EqualTo("Admin"));
        });
    }

    [Test]
    public async Task Refresh_AfterTheAccountIsTurnedOff_IsRefused()
    {
        (TestTokens tokens, _) = await LoginAsync();
        await _factory.TurnOffAsync(_anaId);

        using HttpResponseMessage response = await RefreshAsync(tokens.RefreshToken);

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Auth.InvalidRefreshToken"));
        });
    }

    [Test]
    public async Task TwoRefreshesAtTheSameMoment_GiveOneSuccess_AndTheWinnerStaysSignedIn()
    {
        // Each request waits before its first save until the other is there too. So both have read the token as unused,
        // every time, instead of only when the timing happens to be right.
        using Barrier bothHaveRead = new(participantCount: 2);
        using EndpointsApiFactory factory = new()
        {
            ConfigureServices = services =>
            {
                services.RemoveAll<IUnitOfWork>();
                services.AddScoped<UnitOfWork>();
                services.AddScoped<IUnitOfWork>(provider => new WaitingUnitOfWork(provider.GetRequiredService<UnitOfWork>(), bothHaveRead));
            },
        };
        using HttpClient client = factory.CreateClient();
        (TestTokens tokens, _) = await LoginAsync();

        HttpResponseMessage[] responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/identity/auth/refresh-token", new { refreshToken = tokens.RefreshToken }),
            client.PostAsJsonAsync("/api/identity/auth/refresh-token", new { refreshToken = tokens.RefreshToken }));

        Assert.That(
            responses.Select(response => response.StatusCode),
            Is.EquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized }));

        string winner = (await BodyAsync(responses.Single(response => response.IsSuccessStatusCode))).GetProperty("refreshToken").GetString()!;
        using HttpResponseMessage next = await RefreshAsync(winner);
        Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>Saves only once two requests have arrived here.</summary>
    private sealed class WaitingUnitOfWork(UnitOfWork inner, Barrier barrier) : IUnitOfWork
    {
        public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken)
        {
            // On another thread, because waiting here would block the one that the second request may need.
            bool bothArrived = await Task.Run(() => barrier.SignalAndWait(TimeSpan.FromSeconds(10), cancellationToken), cancellationToken);
            Assert.That(bothArrived, Is.True, "The second request never came to its save.");
            return await inner.SaveChangesAsync(cancellationToken);
        }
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

    // A field left out entirely (not just empty) must give our own 400: camelCase field and our code.
    // Login is included because every request record shares the rule.
    [TestCase("/api/identity/auth/refresh-token", "refreshToken")]
    [TestCase("/api/identity/auth/logout", "refreshToken")]
    [TestCase("/api/identity/auth/login", "login")]
    [TestCase("/api/identity/auth/forgot-password", "email")]
    [TestCase("/api/identity/auth/reset-password", "code")]
    [TestCase("/api/identity/auth/reset-password", "newPassword")]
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
