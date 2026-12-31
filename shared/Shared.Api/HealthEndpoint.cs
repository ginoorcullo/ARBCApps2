using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Shared.Api;

/// <summary>The <c>GET /health</c> address of every API.</summary>
public static class HealthEndpoint
{
    /// <summary>The response header with the running commit.</summary>
    public const string CommitHeader = "X-App-Commit";

    /// <summary>The setting the commit is read from. Render sets it.</summary>
    private const string CommitSetting = "RENDER_GIT_COMMIT";

    /// <summary>
    /// Adds <c>GET /health</c>, for Render's health check and the web app's wake-up call. It answers <c>Healthy</c> as
    /// text to anyone, with the running commit in <c>X-App-Commit</c> (<c>unknown</c> when not on Render). A release
    /// waits until that header shows the tagged commit, which proves the new version is serving.
    /// </summary>
    /// <remarks>
    /// Needs <c>services.AddHealthChecks()</c>. Don't add a database check there: every call would wake Neon.
    /// </remarks>
    /// <param name="app">The app.</param>
    /// <returns>The endpoint's conventions, for further changes.</returns>
    public static IEndpointConventionBuilder MapHealthWithCommit(this WebApplication app)
    {
        string commit = app.Configuration[CommitSetting] ?? "unknown";

        return app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = (context, report) =>
            {
                context.Response.Headers[CommitHeader] = commit;
                context.Response.ContentType = "text/plain";
                return context.Response.WriteAsync(report.Status.ToString(), context.RequestAborted);
            },
        }).AllowAnonymous();
    }
}
