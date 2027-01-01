using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>End to end: sign in, and see who I am and what I can open.</summary>
public class LoginAndMeTests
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
        _anaId = await _factory.SeedUserAsync("ana", Password, ("conference", "Host"), ("hub", "Admin"));
    }

    private Task<HttpResponseMessage> PostLoginAsync(string login, string password) =>
        _client.PostAsJsonAsync("/api/identity/auth/login", new { login, password });

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Test]
    public async Task Smoke_SeededUserCanSignIn()
    {
        // Proves the factory really talks to the test container.
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);

        Assert.That(tokens.AccessToken, Is.Not.Empty);
    }

    [Test]
    public async Task LoginByUsername_ReturnsEveryTokenField()
    {
        using HttpResponseMessage response = await PostLoginAsync("ana", Password);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("tokenType").GetString(), Is.EqualTo("Bearer"));
            Assert.That(body.GetProperty("accessToken").GetString(), Is.Not.Empty);
            Assert.That(body.GetProperty("refreshToken").GetString(), Has.Length.EqualTo(43));
            Assert.That(body.GetProperty("accessTokenExpiresAt").GetDateTimeOffset(), Is.GreaterThan(DateTimeOffset.UtcNow));
            Assert.That(body.GetProperty("refreshTokenExpiresAt").GetDateTimeOffset(), Is.GreaterThan(DateTimeOffset.UtcNow.AddDays(6)));
        });
    }

    [Test]
    public async Task LoginByUpperCaseEmail_Succeeds()
    {
        using HttpResponseMessage response = await PostLoginAsync("ANA@EXAMPLE.COM", Password);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task WrongPasswordAndUnknownLogin_GiveIdenticalProblems()
    {
        using HttpResponseMessage wrongPassword = await PostLoginAsync("ana", "wrong password!");
        using HttpResponseMessage unknownLogin = await PostLoginAsync("nobody", Password);

        JsonElement first = await BodyAsync(wrongPassword);
        JsonElement second = await BodyAsync(unknownLogin);
        Assert.Multiple(() =>
        {
            Assert.That(wrongPassword.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(unknownLogin.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(first.GetProperty("code").GetString(), Is.EqualTo("Auth.InvalidCredentials"));
            Assert.That(second.GetProperty("code").GetString(), Is.EqualTo("Auth.InvalidCredentials"));
            Assert.That(first.GetProperty("detail").GetString(), Is.EqualTo(second.GetProperty("detail").GetString()));
        });
    }

    [Test]
    public async Task Me_WithToken_ReturnsProfileWithoutPassword()
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);

        using HttpResponseMessage response = await _client.GetAsync("/api/identity/auth/me");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        JsonElement body = await BodyAsync(response);
        string raw = await response.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("username").GetString(), Is.EqualTo("ana"));
            Assert.That(body.GetProperty("email").GetString(), Is.EqualTo("ana@example.com"));
            Assert.That(body.GetProperty("roles").GetRawText(), Is.EqualTo("""{"conference":"Host","hub":"Admin"}"""));
            Assert.That(raw, Does.Not.Contain("password").IgnoreCase);
        });
    }

    [Test]
    public async Task Me_WithoutAnyRole_ReturnsNoApps()
    {
        await _factory.SeedUserAsync("ben", Password);
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ben", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);

        using HttpResponseMessage response = await _client.GetAsync("/api/identity/auth/me");

        Assert.That((await BodyAsync(response)).GetProperty("roles").GetRawText(), Is.EqualTo("{}"));
    }

    [Test]
    public async Task AccessToken_HasTheRoleOfEachApp()
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ana", Password);

        JsonWebToken jwt = new(tokens.AccessToken);
        Assert.Multiple(() =>
        {
            Assert.That(jwt.Issuer, Is.EqualTo(ApiFactory.TestIssuer));
            Assert.That(jwt.Subject, Is.EqualTo(_anaId.ToString()));
            Assert.That(jwt.GetClaim("role.conference").Value, Is.EqualTo("Host"));
            Assert.That(jwt.GetClaim("role.hub").Value, Is.EqualTo("Admin"));
        });
    }

    [Test]
    public async Task TurnedOffAccount_GetsTheSameProblemAsAWrongPassword()
    {
        using HttpResponseMessage wrongPassword = await PostLoginAsync("ana", "wrong password!");
        await _factory.TurnOffAsync(_anaId);

        using HttpResponseMessage turnedOff = await PostLoginAsync("ana", Password);

        JsonElement expected = await BodyAsync(wrongPassword);
        JsonElement actual = await BodyAsync(turnedOff);
        Assert.Multiple(() =>
        {
            Assert.That(turnedOff.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(actual.GetProperty("code").GetString(), Is.EqualTo(expected.GetProperty("code").GetString()));
            Assert.That(actual.GetProperty("detail").GetString(), Is.EqualTo(expected.GetProperty("detail").GetString()));
        });
    }

    [Test]
    public async Task SigningIn_RemovesTokensOfEndedSessions()
    {
        await EndpointsApiFactory.LoginAsync(_client, "ana", Password);
        await _factory.ReadAsync(context => context.Database.ExecuteSqlAsync(
            $"UPDATE identity.\"RefreshToken\" SET \"ExpiresAt\" = now() - interval '1 minute'", CancellationToken.None));

        await EndpointsApiFactory.LoginAsync(_client, "ana", Password);

        int left = await _factory.ReadAsync(context => context.RefreshTokens.CountAsync(CancellationToken.None));
        Assert.That(left, Is.EqualTo(1));
    }

    [Test]
    public async Task Me_WithoutToken_Returns401()
    {
        using HttpResponseMessage response = await _client.GetAsync("/api/identity/auth/me");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task FiveWrongPasswords_ThenCorrectOne_IsStillRefused()
    {
        for (int i = 0; i < 5; i++)
        {
            using HttpResponseMessage failed = await PostLoginAsync("ana", "wrong password!");
        }

        using HttpResponseMessage response = await PostLoginAsync("ana", Password);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task InvalidInput_Returns400WithFieldErrors()
    {
        using HttpResponseMessage response = await PostLoginAsync("", "");

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Validation.Failed"));
            Assert.That(body.GetProperty("errors").TryGetProperty("login", out _), Is.True);
        });
    }
}
