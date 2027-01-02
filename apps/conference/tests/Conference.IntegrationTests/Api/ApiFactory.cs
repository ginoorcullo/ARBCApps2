using Conference.Infrastructure.Identity;
using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Conference.IntegrationTests.Api;

/// <summary>
/// Starts the API in memory for tests, in a chosen hosting environment.
/// </summary>
/// <param name="environment">The hosting environment name, for example "Development" or "Production".</param>
public class ApiFactory(string environment = "Development") : WebApplicationFactory<Program>
{
    /// <summary>The placeholder connection string. Nothing connects to it; it only satisfies the startup checks.</summary>
    public const string PlaceholderConnectionString =
        "Host=localhost;Database=placeholder;Username=placeholder;Password=placeholder;SSL Mode=Require";

    /// <summary>A test-only signing key (32 zero bytes, Base64). Never use it outside tests.</summary>
    public const string TestSigningKey = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    /// <summary>
    /// The one origin the API accepts browser calls from in tests. HTTPS, so it is also valid outside Development
    /// (feature 006, research R10).
    /// </summary>
    public const string TestOrigin = "https://ui.example.test";

    /// <summary>
    /// Where presentations are kept in this host (feature 018, research R8): memory, never R2. Two factories given the
    /// same instance stand for one API restarting on the same bucket.
    /// </summary>
    public InMemoryObjectStorage Storage { get; init; } = new(TimeProvider.System);

    /// <summary>
    /// Identity, as this host sees it. Out of reach unless a test says otherwise, and never a real network call.
    /// </summary>
    public FakeIdentity Identity { get; } = new();

    /// <summary>
    /// Settings that override everything else. Added last, so they beat appsettings and any developer
    /// user-secrets (which load in the Development environment).
    /// </summary>
    /// <remarks>
    /// <para>
    /// The submit limits are set very high: endpoint tests submit many questions from one test client, and the
    /// shipped flood limit would refuse them (feature 007, research R10). Tests of the limit set their own values.
    /// </para>
    /// <para>
    /// The <c>PresentationStorage</c> placeholders satisfy the startup check outside Development and hide a
    /// developer's real R2 keys from user-secrets. Nothing connects with them: <see cref="Storage"/> replaces the
    /// storage.
    /// </para>
    /// </remarks>
    protected virtual IDictionary<string, string?> Overrides => new Dictionary<string, string?>
    {
        ["ConnectionStrings:Default"] = PlaceholderConnectionString,
        ["Auth:SigningKey"] = TestSigningKey,
        ["HubToken:Issuer"] = TestHubTokens.Issuer,
        ["HubToken:PublicKeys:0"] = TestHubTokens.PublicKey,
        ["Identity:BaseUrl"] = "https://identity.example.test",
        ["Cors:AllowedOrigins:0"] = TestOrigin,
        ["QuestionSubmitLimits:PerGuestPermitLimit"] = "100000",
        ["QuestionSubmitLimits:PerNetworkPermitLimit"] = "100000",
        ["PresentationStorage:AccountId"] = "test-account",
        ["PresentationStorage:Bucket"] = "test-bucket",
        ["PresentationStorage:AccessKeyId"] = "test-access-key",
        ["PresentationStorage:SecretAccessKey"] = "test-secret",
    };

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(Overrides));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IObjectStorage>();
            services.AddSingleton<IObjectStorage>(Storage);
            services.AddHttpClient(IdentitySpeakerDirectory.ClientName).ConfigurePrimaryHttpMessageHandler(() => Identity);
        });
    }
}
