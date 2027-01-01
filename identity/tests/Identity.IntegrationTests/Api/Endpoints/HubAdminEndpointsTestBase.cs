using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Identity.Application.Abstractions.Persistence;
using Identity.Infrastructure.Persistence;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Shared.Domain;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>
/// Runs the API with one account, the hub admin "boss", who is signed in. Every test starts with only that account.
/// </summary>
public abstract class HubAdminEndpointsTestBase
{
    /// <summary>The password of every account that these tests add.</summary>
    protected const string Password = "correct horse battery";

    private readonly List<HttpClient> _clients = [];

    // The properties below are assigned in OneTimeSetUp or SetUp, which NUnit runs before any test.

    /// <summary>The running API.</summary>
    protected EndpointsApiFactory Factory { get; private set; } = null!;

    /// <summary>A client that is signed in as the hub admin.</summary>
    protected HttpClient Boss { get; private set; } = null!;

    /// <summary>A client that isn't signed in.</summary>
    protected HttpClient Anonymous { get; private set; } = null!;

    /// <summary>The hub admin's ID.</summary>
    protected Guid BossId { get; private set; }

    /// <summary>Everything the API wrote to its log since the test began.</summary>
    protected CapturingLoggerProvider Log { get; } = new();

    /// <summary>
    /// What happens between reading and saving of the next request that saves something, for example another request. It runs
    /// once, so the requests it makes save normally. With this, "at the same moment" happens every time, not by luck.
    /// </summary>
    protected Func<Task>? BeforeNextSave { get; set; }

    /// <summary>Starts the API.</summary>
    [OneTimeSetUp]
    public void StartApi()
    {
        Factory = new EndpointsApiFactory
        {
            ConfigureServices = services =>
            {
                services.AddSingleton<ILoggerProvider>(Log);
                services.RemoveAll<IUnitOfWork>();
                services.AddScoped<UnitOfWork>();
                services.AddScoped<IUnitOfWork>(
                    provider => new InterruptedUnitOfWork(provider.GetRequiredService<UnitOfWork>(), TakeBeforeNextSave));
            },
        };
    }

    /// <summary>Stops the API.</summary>
    [OneTimeTearDown]
    public void StopApi() => Factory.Dispose();

    /// <summary>Starts again with only the hub admin.</summary>
    /// <returns>A task that completes when the hub admin is signed in.</returns>
    [SetUp]
    public async Task SignInBossAsync()
    {
        BeforeNextSave = null;
        await Factory.ResetDatabaseAsync();
        BossId = await Factory.SeedUserAsync("boss", Password, ("hub", "Admin"));
        Boss = await SignInAsync("boss");
        Anonymous = Factory.CreateClient();
        Log.Messages.Clear();
    }

    /// <summary>Disposes the clients of this test.</summary>
    [TearDown]
    public void DisposeClients()
    {
        Anonymous.Dispose();
        _clients.ForEach(client => client.Dispose());
        _clients.Clear();
    }

    /// <summary>Signs in someone who has the usual password.</summary>
    /// <param name="username">Their username.</param>
    /// <returns>A client with their access token; disposed after the test.</returns>
    protected async Task<HttpClient> SignInAsync(string username)
    {
        HttpClient client = NewClient();
        EndpointsApiFactory.UseToken(client, (await EndpointsApiFactory.LoginAsync(client, username, Password)).AccessToken);
        return client;
    }

    /// <summary>Tries to sign in, for tests where that may fail.</summary>
    /// <param name="login">Email or username.</param>
    /// <param name="password">The password.</param>
    /// <returns>The answer.</returns>
    protected Task<HttpResponseMessage> TryLoginAsync(string login, string password = Password) =>
        Anonymous.PostAsJsonAsync("/api/identity/auth/login", new { login, password });

    /// <summary>Renews a session.</summary>
    /// <param name="refreshToken">The refresh token.</param>
    /// <returns>The answer.</returns>
    protected Task<HttpResponseMessage> RenewAsync(string refreshToken) =>
        Anonymous.PostAsJsonAsync("/api/identity/auth/refresh-token", new { refreshToken });

    /// <summary>Gives a role as the hub admin.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="app">The app's code.</param>
    /// <param name="role">The role's name.</param>
    /// <returns>The answer.</returns>
    protected Task<HttpResponseMessage> GiveRoleAsync(Guid accountId, string app, string? role) =>
        Boss.PutAsJsonAsync($"/api/identity/accounts/{accountId}/roles/{app}", new { role });

    /// <summary>Takes a role away as the hub admin.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="app">The app's code.</param>
    /// <returns>The answer.</returns>
    protected Task<HttpResponseMessage> RemoveRoleAsync(Guid accountId, string app) =>
        Boss.DeleteAsync($"/api/identity/accounts/{accountId}/roles/{app}");

    /// <summary>Turns an account off or on as the hub admin.</summary>
    /// <param name="accountId">The account.</param>
    /// <param name="isActive">Whether it must be on.</param>
    /// <returns>The answer.</returns>
    protected Task<HttpResponseMessage> SetActiveAsync(Guid accountId, bool? isActive) =>
        Boss.PutAsJsonAsync($"/api/identity/accounts/{accountId}/active", new { isActive });

    /// <summary>Asks for a reset code as the hub admin.</summary>
    /// <param name="accountId">The account.</param>
    /// <returns>The answer.</returns>
    protected Task<HttpResponseMessage> CreateResetCodeAsync(Guid accountId) =>
        Boss.PostAsync($"/api/identity/accounts/{accountId}/reset-code", content: null);

    /// <summary>Reads the JSON of an answer.</summary>
    /// <param name="response">The answer.</param>
    /// <returns>The JSON.</returns>
    protected static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    /// <summary>Checks that an answer is the expected refusal.</summary>
    /// <param name="response">The answer.</param>
    /// <param name="status">The expected status.</param>
    /// <param name="code">The expected code.</param>
    /// <returns>A task that completes when it is checked.</returns>
    protected static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(status), body);
        Assert.That(JsonDocument.Parse(body).RootElement.GetProperty("code").GetString(), Is.EqualTo(code));
    }

    /// <summary>Reads the map of roles in an account's JSON.</summary>
    /// <param name="account">The account.</param>
    /// <returns>The role per app.</returns>
    protected static Dictionary<string, string?> RolesOf(JsonElement account) =>
        account.GetProperty("roles").EnumerateObject().ToDictionary(role => role.Name, role => role.Value.GetString());

    /// <summary>Reads every role in the access token of a sign-in or renewal.</summary>
    /// <param name="response">The answer of the sign-in or renewal.</param>
    /// <returns>The role per app.</returns>
    protected static async Task<Dictionary<string, string>> TokenRolesAsync(HttpResponseMessage response)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        string? accessToken = (await BodyAsync(response)).GetProperty("accessToken").GetString();
        return new JsonWebToken(accessToken).Claims
            .Where(claim => claim.Type.StartsWith("role", StringComparison.Ordinal))
            .ToDictionary(claim => claim.Type, claim => claim.Value);
    }

    private HttpClient NewClient()
    {
        HttpClient client = Factory.CreateClient();
        _clients.Add(client);
        return client;
    }

    private Func<Task>? TakeBeforeNextSave()
    {
        Func<Task>? action = BeforeNextSave;
        BeforeNextSave = null;
        return action;
    }

    /// <summary>Lets something else happen just before the real save.</summary>
    private sealed class InterruptedUnitOfWork(UnitOfWork inner, Func<Func<Task>?> takeAction) : IUnitOfWork
    {
        public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken)
        {
            if (takeAction() is { } action)
            {
                await action();
            }

            return await inner.SaveChangesAsync(cancellationToken);
        }
    }
}
