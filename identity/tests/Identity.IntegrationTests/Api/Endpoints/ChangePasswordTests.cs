using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>End to end: change my password.</summary>
public class ChangePasswordTests
{
    private const string Password = "correct horse battery";
    private const string NewPassword = "a whole new password";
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
        _anaId = await _factory.SeedUserAsync("ana", Password);
    }

    private Task<HttpResponseMessage> ChangeAsync(string currentPassword, string newPassword) =>
        _client.PostAsJsonAsync("/api/identity/auth/change-password", new { currentPassword, newPassword });

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
        _client.PostAsJsonAsync("/api/identity/auth/refresh-token", new { refreshToken });

    private Task<HttpResponseMessage> LoginAsync(string password) =>
        _client.PostAsJsonAsync("/api/identity/auth/login", new { login = "ana", password });

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString();

    [Test]
    public async Task ChangeFromSessionA_EndsSessionB_KeepsA_AndOnlyTheNewPasswordWorks()
    {
        TestTokens sessionA = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        TestTokens sessionB = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        EndpointsApiFactory.UseToken(_client, sessionA.AccessToken);

        using HttpResponseMessage change = await ChangeAsync(Password, NewPassword);
        EndpointsApiFactory.UseToken(_client, null);
        using HttpResponseMessage refreshB = await RefreshAsync(sessionB.RefreshToken);
        using HttpResponseMessage refreshA = await RefreshAsync(sessionA.RefreshToken);
        using HttpResponseMessage oldLogin = await LoginAsync(Password);
        using HttpResponseMessage newLogin = await LoginAsync(NewPassword);

        Assert.Multiple(() =>
        {
            Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(refreshB.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(refreshA.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(oldLogin.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(newLogin.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task WrongCurrentPassword_Returns400CurrentPasswordIncorrect()
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);

        using HttpResponseMessage response = await ChangeAsync("not my password", NewPassword);

        string? code = await CodeAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(code, Is.EqualTo("Auth.CurrentPasswordIncorrect"));
        });
    }

    [Test]
    public async Task SamePassword_Returns400PasswordUnchanged()
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);

        using HttpResponseMessage response = await ChangeAsync(Password, Password);

        string? code = await CodeAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(code, Is.EqualTo("Auth.PasswordUnchanged"));
        });
    }

    [Test]
    public async Task LockedAfterFiveWrongTries_Returns429()
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);
        for (int i = 0; i < 5; i++)
        {
            using HttpResponseMessage wrong = await ChangeAsync("not my password", NewPassword);
        }

        using HttpResponseMessage response = await ChangeAsync(Password, NewPassword);

        string? code = await CodeAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(code, Is.EqualTo("Auth.AccountLocked"));
        });
    }

    [Test]
    public async Task TurnedOffAccount_WithATokenThatStillWorks_Returns401()
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);
        await _factory.TurnOffAsync(_anaId);

        using HttpResponseMessage response = await ChangeAsync(Password, NewPassword);

        string? code = await CodeAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(code, Is.EqualTo("Auth.UserNotFound"));
        });
    }

    [Test]
    public async Task NoToken_Returns401()
    {
        using HttpResponseMessage response = await ChangeAsync(Password, NewPassword);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
