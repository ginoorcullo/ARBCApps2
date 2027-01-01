using System.Net;

namespace Identity.IntegrationTests.Api;

/// <summary>
/// <c>GET /health</c> for Render's health check and the UI's wake-up call and its
/// <c>X-App-Commit</c> header, which the release waits on to know that the new version runs.
/// </summary>
public class HealthTests
{
    private const string CommitHeader = "X-App-Commit";

    [Test]
    public async Task Health_WithoutSigningIn_IsHealthy()
    {
        // The placeholder connection string is enough: the health check never touches the database.
        using ApiFactory factory = new();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health", CancellationToken.None);
        string body = await response.Content.ReadAsStringAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Is.EqualTo("Healthy"));
            Assert.That(Header(response, CommitHeader), Is.EqualTo("unknown"));
        });
    }

    [Test]
    public async Task Health_WithRenderCommit_ReportsIt()
    {
        const string commit = "0123456789abcdef0123456789abcdef01234567";
        using CommitApiFactory factory = new(commit);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health", CancellationToken.None);
        string body = await response.Content.ReadAsStringAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Is.EqualTo("Healthy"));
            Assert.That(Header(response, CommitHeader), Is.EqualTo(commit));
        });
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? string.Join(",", values) : null;

    /// <summary>An <see cref="ApiFactory"/> where Render's <c>RENDER_GIT_COMMIT</c> is set.</summary>
    private sealed class CommitApiFactory(string commit) : ApiFactory
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                settings["RENDER_GIT_COMMIT"] = commit;
                return settings;
            }
        }
    }
}
