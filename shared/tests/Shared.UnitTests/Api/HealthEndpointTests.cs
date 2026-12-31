using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shared.Api;

namespace Shared.UnitTests.Api;

/// <summary>Calls the mapped <c>/health</c> endpoint directly, without starting a web server.</summary>
public class HealthEndpointTests
{
    private const string CommitHeader = "X-App-Commit";

    [Test]
    public async Task Health_AnswersHealthyWithTheRunningCommit()
    {
        const string commit = "0123456789abcdef0123456789abcdef01234567";

        (HttpResponse response, string body) = await GetHealthAsync(commit);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
            Assert.That(response.ContentType, Is.EqualTo("text/plain"));
            Assert.That(body, Is.EqualTo("Healthy"));
            Assert.That(response.Headers[CommitHeader].ToString(), Is.EqualTo(commit));
        });
    }

    [Test]
    public async Task Health_WithoutACommit_SaysUnknown()
    {
        (HttpResponse response, _) = await GetHealthAsync(commit: null);

        Assert.That(response.Headers[CommitHeader].ToString(), Is.EqualTo("unknown"));
    }

    [Test]
    public async Task Health_NeedsNoSignIn()
    {
        await using WebApplication app = BuildApp(commit: null);

        Assert.That(HealthOf(app).Metadata.GetMetadata<IAllowAnonymous>(), Is.Not.Null);
    }

    private static WebApplication BuildApp(string? commit)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration["RENDER_GIT_COMMIT"] = commit;
        builder.Services.AddHealthChecks();

        WebApplication app = builder.Build();
        app.MapHealthWithCommit();
        return app;
    }

    private static RouteEndpoint HealthOf(WebApplication app) =>
        ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == "/health");

    private static async Task<(HttpResponse Response, string Body)> GetHealthAsync(string? commit)
    {
        await using WebApplication app = BuildApp(commit);
        using MemoryStream body = new();
        DefaultHttpContext context = new() { RequestServices = app.Services };
        context.Response.Body = body;

        await HealthOf(app).RequestDelegate!(context);

        return (context.Response, System.Text.Encoding.UTF8.GetString(body.ToArray()));
    }
}
