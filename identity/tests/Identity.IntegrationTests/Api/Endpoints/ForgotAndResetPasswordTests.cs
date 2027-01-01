using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>End to end: recover a forgotten password.</summary>
public class ForgotAndResetPasswordTests
{
    private const string Password = "correct horse battery";
    private const string NewPassword = "a whole new password";
    private readonly CapturingResetSender _sender = new();
    private EndpointsApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _client = null!;
    private Guid _anaId;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new EndpointsApiFactory
        {
            ConfigureServices = services => services.Replace(ServiceDescriptor.Singleton<IPasswordResetSender>(_sender)),
        };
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
        _sender.Codes.Clear();
        await _factory.ResetDatabaseAsync();
        _anaId = await _factory.SeedUserAsync("ana", Password);
    }

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        _client.PostAsJsonAsync("/api/identity/auth/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetAsync(string code) =>
        _client.PostAsJsonAsync("/api/identity/auth/reset-password", new { code, newPassword = NewPassword });

    private static async Task<string?> CodeOfAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();

    private async Task<string> RequestCodeAsync()
    {
        using HttpResponseMessage response = await ForgotAsync("ana@example.com");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        return _sender.Codes.Last();
    }

    [Test]
    public async Task KnownAndUnknownEmail_BothAnswer202WithTheSameBody_OnlyOneCodeSent()
    {
        using HttpResponseMessage known = await ForgotAsync("ana@example.com");
        using HttpResponseMessage unknown = await ForgotAsync("nobody@example.com");

        string knownBody = await known.Content.ReadAsStringAsync();
        string unknownBody = await unknown.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(known.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(knownBody, Is.EqualTo(unknownBody));
            Assert.That(_sender.Codes, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Reset_SetsTheNewPassword_EndsOldSessions_AndTheCodeWorksOnce()
    {
        TestTokens before = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        string code = await RequestCodeAsync();

        using HttpResponseMessage reset = await ResetAsync(code);
        using HttpResponseMessage newLogin = await _client.PostAsJsonAsync("/api/identity/auth/login", new { login = "ana", password = NewPassword });
        using HttpResponseMessage oldRefresh = await _client.PostAsJsonAsync("/api/identity/auth/refresh-token", new { refreshToken = before.RefreshToken });
        using HttpResponseMessage again = await ResetAsync(code);

        string? againCode = await CodeOfAsync(again);
        Assert.Multiple(() =>
        {
            Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(newLogin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(oldRefresh.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(againCode, Is.EqualTo("Auth.InvalidResetCode"));
        });
    }

    [Test]
    public async Task ANewerCode_CancelsTheOlderOne()
    {
        string first = await RequestCodeAsync();
        await RequestCodeAsync();

        using HttpResponseMessage response = await ResetAsync(first);

        string? code = await CodeOfAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(code, Is.EqualTo("Auth.InvalidResetCode"));
        });
    }

    [Test]
    public async Task UnknownCode_Returns400InvalidResetCode()
    {
        using HttpResponseMessage response = await ResetAsync("never-issued");

        Assert.That(await CodeOfAsync(response), Is.EqualTo("Auth.InvalidResetCode"));
    }

    [Test]
    public async Task TurnedOffAccount_CantUseItsCode_AndGetsNoNewOne()
    {
        string code = await RequestCodeAsync();
        await _factory.TurnOffAsync(_anaId);

        using HttpResponseMessage reset = await ResetAsync(code);
        using HttpResponseMessage forgot = await ForgotAsync("ana@example.com");

        string? resetCode = await CodeOfAsync(reset);
        Assert.Multiple(() =>
        {
            Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(resetCode, Is.EqualTo("Auth.InvalidResetCode"));
            Assert.That(forgot.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(_sender.Codes, Has.Count.EqualTo(1));
        });
    }

    /// <summary>Keeps the codes the API "sends", so the test can use them.</summary>
    private sealed class CapturingResetSender : IPasswordResetSender
    {
        public ConcurrentQueue<string> Codes { get; } = new();

        public bool CanDeliver => true;

        public Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken)
        {
            Codes.Enqueue(code);
            return Task.CompletedTask;
        }
    }
}
