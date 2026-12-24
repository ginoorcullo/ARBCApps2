using System.Net;
using Microsoft.Extensions.Options;

namespace Conference.IntegrationTests.Api.Cors;

/// <summary>
/// The API refuses to start with an unsafe or malformed <c>Cors:AllowedOrigins</c> list (feature 006 FR-007,
/// contracts/cors.md).
/// </summary>
public class UiCorsOptionsTests
{
    [TestCase("*")]
    [TestCase("https://x.example/path")]
    [TestCase("https://x.example/")]
    [TestCase("https://x.example?q=1")]
    [TestCase("ftp://x.example")]
    [TestCase("not a url")]
    public void MalformedOrigin_RefusesToStart(string origin)
    {
        string message = StartupFailureMessage("Development", origin);

        Assert.Multiple(() =>
        {
            Assert.That(message, Does.Contain("Cors:AllowedOrigins"));
            Assert.That(message, Does.Contain(origin));
        });
    }

    [Test]
    public void HttpOriginOutsideDevelopment_RefusesToStart()
    {
        string message = StartupFailureMessage("Production", "http://x.example");

        Assert.That(message, Does.Contain("Cors:AllowedOrigins").And.Contain("https"));
    }

    [Test]
    public void EmptyListOutsideDevelopment_RefusesToStart()
    {
        string message = StartupFailureMessage("Production", origin: null);

        Assert.That(message, Does.Contain("Cors:AllowedOrigins").And.Contain("at least one"));
    }

    [Test]
    public async Task HttpLocalhostInDevelopment_Starts()
    {
        await AssertStartsAsync("Development", "http://localhost:5173");
    }

    [Test]
    public async Task HttpsOriginInProduction_Starts()
    {
        await AssertStartsAsync("Production", ApiFactory.TestOrigin);
    }

    private static async Task AssertStartsAsync(string environment, string origin)
    {
        using OriginsApiFactory factory = new(environment, origin);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health", CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>Starts the API with one origin (or none) and returns the options-validation message it fails with.</summary>
    private static string StartupFailureMessage(string environment, string? origin)
    {
        using OriginsApiFactory factory = new(environment, origin);

        Exception? exception = null;
        try
        {
            using HttpClient _ = factory.CreateClient();
        }
        catch (Exception caught)
        {
            exception = caught;
        }

        Assert.That(exception, Is.Not.Null, "Expected the API to refuse to start.");

        // exception is non-null here: the Assert above stops the test otherwise.
        IEnumerable<Exception> candidates = exception is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions
            : [exception!];

        OptionsValidationException? validation = candidates.OfType<OptionsValidationException>().FirstOrDefault();
        Assert.That(validation, Is.Not.Null, $"Expected an OptionsValidationException, got: {exception}");

        // Non-null for the same reason: the Assert above stops the test otherwise.
        return validation!.Message;
    }

    /// <summary>An <see cref="ApiFactory"/> whose allow-list holds exactly one origin, or none.</summary>
    private sealed class OriginsApiFactory(string environment, string? origin) : ApiFactory(environment)
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                if (origin is null)
                {
                    settings.Remove("Cors:AllowedOrigins:0");
                }
                else
                {
                    settings["Cors:AllowedOrigins:0"] = origin;
                }

                return settings;
            }
        }
    }
}
