using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shared.Api;

namespace Shared.UnitTests.Api;

/// <summary>
/// Sends test requests through ASP.NET Core's own forwarded headers middleware, configured the way an API does it.
/// </summary>
public class ForwardedHeadersSetupTests
{
    private const string Client = "203.0.113.7";
    private const string Edge = "198.51.100.20";

    // Render's internal proxy: a private address, but not loopback, which is all the middleware trusts by default.
    private const string Proxy = "10.1.2.3";

    [Test]
    public async Task ClientAddress_ComesFromCloudflaresHeader()
    {
        HttpContext context = await SendAsync(new()
        {
            ["CF-Connecting-IP"] = Client,
            ["X-Forwarded-For"] = $"{Client}, {Edge}, {Proxy}",
        });

        Assert.That(context.Connection.RemoteIpAddress, Is.EqualTo(IPAddress.Parse(Client)));
    }

    [Test]
    public async Task ForwardedFor_IsIgnored()
    {
        HttpContext context = await SendAsync(new() { ["X-Forwarded-For"] = Client });

        Assert.That(context.Connection.RemoteIpAddress, Is.EqualTo(IPAddress.Parse(Proxy)));
    }

    [Test]
    public async Task Scheme_ComesFromForwardedProto()
    {
        HttpContext context = await SendAsync(new() { ["CF-Connecting-IP"] = Client, ["X-Forwarded-Proto"] = "https" });

        Assert.That(context.Request.Scheme, Is.EqualTo("https"));
    }

    [Test]
    public async Task WithoutHeaders_TheConnectionsOwnValuesStay()
    {
        HttpContext context = await SendAsync([]);

        Assert.Multiple(() =>
        {
            Assert.That(context.Connection.RemoteIpAddress, Is.EqualTo(IPAddress.Parse(Proxy)));
            Assert.That(context.Request.Scheme, Is.EqualTo("http"));
        });
    }

    /// <summary>Sends a plain http request that arrives from <see cref="Proxy"/> through the middleware.</summary>
    private static async Task<HttpContext> SendAsync(Dictionary<string, string> headers)
    {
        await using ServiceProvider services = new ServiceCollection()
            .AddLogging()
            .AddRenderForwardedHeaders()
            .BuildServiceProvider();

        ApplicationBuilder app = new(services);
        app.UseForwardedHeaders();
        app.Run(_ => Task.CompletedTask);

        DefaultHttpContext context = new() { RequestServices = services };
        context.Request.Scheme = "http";
        context.Connection.RemoteIpAddress = IPAddress.Parse(Proxy);
        foreach ((string name, string value) in headers)
        {
            context.Request.Headers[name] = value;
        }

        await app.Build()(context);
        return context;
    }
}
