using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Identity.IntegrationTests.Api;

/// <summary>
/// Starts the API in memory for tests, in a chosen hosting environment.
/// </summary>
/// <param name="environment">The hosting environment name, for example "Development" or "Production".</param>
public class ApiFactory(string environment = "Development") : WebApplicationFactory<Program>
{
    /// <summary>The placeholder connection string. Nothing connects to it; it only satisfies the startup checks.</summary>
    public const string PlaceholderConnectionString =
        "Host=localhost;Database=placeholder;Username=placeholder;Password=placeholder;SSL Mode=Require";

    /// <summary>The name of the hub in tests, so a token from a real hub would be refused.</summary>
    public const string TestIssuer = "arbc-hub-tests";

    /// <summary>
    /// The one origin the API accepts browser calls from in tests. HTTPS, so it is also valid outside Development.
    /// </summary>
    public const string TestOrigin = "https://ui.example.test";

    /// <summary>
    /// Settings that override everything else. Added last, so they beat appsettings and any developer
    /// user-secrets (which load in the Development environment).
    /// </summary>
    protected virtual IDictionary<string, string?> Overrides => new Dictionary<string, string?>
    {
        ["ConnectionStrings:Default"] = PlaceholderConnectionString,
        ["Auth:SigningKey"] = TestSigningKeys.Private,
        ["HubToken:Issuer"] = TestIssuer,
        ["HubToken:PublicKeys:0"] = TestSigningKeys.Public,
        ["Cors:AllowedOrigins:0"] = TestOrigin,
    };

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(Overrides));
    }
}
