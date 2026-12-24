using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Conference.IntegrationTests.Api.Hubs;

/// <summary>
/// The hub's URL carries <c>?access_token=</c>, and ASP.NET Core writes "Request starting" lines with the full URL at
/// Information. If those categories ever log at Information in Production, live tokens reach Render's logs (spec
/// FR-016, research R6). This catches a committed change to <c>appsettings.json</c>; an override set on Render's
/// dashboard can't be seen from here (<c>documentation/render-setup.md</c>).
/// </summary>
[TestFixture]
public sealed class LiveUpdatesLoggingTests
{
    [TestCase("Microsoft.AspNetCore.Hosting.Diagnostics")]
    [TestCase("Microsoft.AspNetCore.Http.Connections")]
    public void Production_DoesNotLogRequestUrlsAtInformation(string category)
    {
        using ApiFactory factory = new("Production");
        ILoggerFactory loggers = factory.Services.GetRequiredService<ILoggerFactory>();

        Assert.That(loggers.CreateLogger(category).IsEnabled(LogLevel.Information), Is.False);
    }
}
