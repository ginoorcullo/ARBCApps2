using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Conference.Domain.References;

namespace Conference.IntegrationTests.Api.Endpoints;

/// <summary>User Story 2 end to end: an Admin creates accounts (quickstart.md rows 5–8).</summary>
public class SignupTests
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
        await _factory.SeedUserAsync("admin", Password, AccessId.Admin);
        await _factory.SeedUserAsync("host", Password, AccessId.Host);
    }

    private static object Ben(string email = "ben@example.com", string username = "ben", string accessLevel = "Host") => new
    {
        firstName = "Ben",
        lastName = "Cruz",
        email,
        username,
        password = Password,
        accessLevel,
    };

    private async Task SignInAsync(string username)
    {
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, username, Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);
    }

    private Task<HttpResponseMessage> PostSignupAsync(object body) => _client.PostAsJsonAsync("/api/conference/auth/signup", body);

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Test]
    public async Task Admin_CreatesHost_WhoCanThenSignIn()
    {
        await SignInAsync("admin");

        using HttpResponseMessage response = await PostSignupAsync(Ben());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("username").GetString(), Is.EqualTo("ben"));
            Assert.That(body.GetProperty("accessLevel").GetString(), Is.EqualTo("Host"));
            Assert.That(body.GetProperty("id").GetGuid(), Is.Not.EqualTo(Guid.Empty));
        });

        EndpointsApiFactory.UseToken(_client, null);
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ben", Password);
        Assert.That(tokens.AccessToken, Is.Not.Empty);
    }

    [Test]
    public async Task DuplicateEmailOrUsername_InAnotherCase_Returns409()
    {
        await SignInAsync("admin");
        using HttpResponseMessage first = await PostSignupAsync(Ben());

        using HttpResponseMessage sameEmail = await PostSignupAsync(Ben(email: "BEN@example.com", username: "ben2"));
        using HttpResponseMessage sameUsername = await PostSignupAsync(Ben(email: "ben2@example.com", username: "Ben"));

        JsonElement emailBody = await BodyAsync(sameEmail);
        JsonElement usernameBody = await BodyAsync(sameUsername);
        Assert.Multiple(() =>
        {
            Assert.That(sameEmail.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(emailBody.GetProperty("code").GetString(), Is.EqualTo("Auth.EmailInUse"));
            Assert.That(sameUsername.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(usernameBody.GetProperty("code").GetString(), Is.EqualTo("Auth.UsernameTaken"));
        });
    }

    [Test]
    public async Task ThreeInvalidFields_Returns400ListingAllThree()
    {
        await SignInAsync("admin");

        using HttpResponseMessage response = await PostSignupAsync(new
        {
            firstName = "",
            lastName = "Cruz",
            email = "no-at-sign",
            username = "ben",
            password = "short",
            accessLevel = "Host",
        });

        JsonElement errors = (await BodyAsync(response)).GetProperty("errors");
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(errors.TryGetProperty("firstName", out _), Is.True);
            Assert.That(errors.TryGetProperty("email", out _), Is.True);
            Assert.That(errors.TryGetProperty("password", out _), Is.True);
        });
    }

    [Test]
    public async Task MissingFields_Returns400ListingEachOne()
    {
        await SignInAsync("admin");

        using HttpResponseMessage response = await PostSignupAsync(new { firstName = "Ben" });

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Validation.Failed"));
            Assert.That(
                body.GetProperty("errors").EnumerateObject().Select(property => property.Name),
                Is.EquivalentTo(new[] { "lastName", "email", "username", "password", "accessLevel" }));
        });
    }

    [Test]
    public async Task HostToken_Returns403()
    {
        await SignInAsync("host");

        using HttpResponseMessage response = await PostSignupAsync(Ben());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task NoToken_Returns401()
    {
        using HttpResponseMessage response = await PostSignupAsync(Ben());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task GuestAccessLevel_Returns400AccessLevelNotAllowed()
    {
        await SignInAsync("admin");

        using HttpResponseMessage response = await PostSignupAsync(Ben(accessLevel: "Guest"));

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Auth.AccessLevelNotAllowed"));
        });
    }

    // ---------- feature 015 ----------

    [Test]
    public async Task Admin_CreatesCoHost_WhoSiftsThePool_AndKeepsTheLevelOnRenewal()
    {
        await SignInAsync("admin");

        using HttpResponseMessage created = await PostSignupAsync(Ben(accessLevel: "CoHost"));

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), await created.Content.ReadAsStringAsync());
        Assert.That((await BodyAsync(created)).GetProperty("accessLevel").GetString(), Is.EqualTo("CoHost"));

        EndpointsApiFactory.UseToken(_client, null);
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ben", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);
        Assert.That(await MeAccessLevelAsync(), Is.EqualTo("CoHost"));
        using (HttpResponseMessage questions = await _client.GetAsync("/api/conference/questions"))
        using (HttpResponseMessage display = await _client.GetAsync("/api/conference/display"))
        {
            Assert.Multiple(() =>
            {
                Assert.That(questions.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(display.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            });
        }

        // FR-015: renewal keeps the level, so the new access token is still a Co-Host's.
        using HttpResponseMessage renewed = await _client.PostAsJsonAsync("/api/conference/auth/refresh-token", new { refreshToken = tokens.RefreshToken });
        Assert.That(renewed.StatusCode, Is.EqualTo(HttpStatusCode.OK), await renewed.Content.ReadAsStringAsync());
        EndpointsApiFactory.UseToken(_client, (await BodyAsync(renewed)).GetProperty("accessToken").GetString());
        Assert.That(await MeAccessLevelAsync(), Is.EqualTo("CoHost"));
    }

    // ---------- feature 016 ----------

    [Test]
    public async Task Admin_CreatesSpeaker_WhoSignsIn_AndIsStillRefusedTheQuestions()
    {
        await SignInAsync("admin");

        using HttpResponseMessage created = await PostSignupAsync(Ben(accessLevel: "Speaker"));

        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), await created.Content.ReadAsStringAsync());
        Assert.That((await BodyAsync(created)).GetProperty("accessLevel").GetString(), Is.EqualTo("Speaker"));

        EndpointsApiFactory.UseToken(_client, null);
        TestTokens tokens = await EndpointsApiFactory.LoginAsync(_client, "ben", Password);
        EndpointsApiFactory.UseToken(_client, tokens.AccessToken);
        Assert.That(await MeAccessLevelAsync(), Is.EqualTo("Speaker"));
        using HttpResponseMessage questions = await _client.GetAsync("/api/conference/questions");
        using HttpResponseMessage presentations = await _client.GetAsync("/api/conference/presentations");
        Assert.Multiple(() =>
        {
            Assert.That(questions.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(presentations.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [TestCase("Guest")]
    [TestCase("Co-Host")]
    [TestCase("5")]
    public async Task NotCreatableAccessLevel_Returns400_AndCreatesNoAccount(string accessLevel)
    {
        await SignInAsync("admin");

        using HttpResponseMessage response = await PostSignupAsync(Ben(accessLevel: accessLevel));

        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("code").GetString(), Is.EqualTo("Auth.AccessLevelNotAllowed"));
            Assert.That(body.GetProperty("errors").GetProperty("accessLevel")[0].GetString(),
                Is.EqualTo("The access level must be Speaker, Co-Host, Host or Admin."));
        });
        EndpointsApiFactory.UseToken(_client, null);
        using HttpResponseMessage login = await _client.PostAsJsonAsync("/api/conference/auth/login", new { login = "ben", password = Password });
        Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "an account was created anyway");
    }

    private async Task<string?> MeAccessLevelAsync()
    {
        using HttpResponseMessage me = await _client.GetAsync("/api/conference/auth/me");
        Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK), await me.Content.ReadAsStringAsync());
        return (await BodyAsync(me)).GetProperty("accessLevel").GetString();
    }
}
