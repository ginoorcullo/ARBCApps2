using Conference.Api.Cors;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Conference.Api.Hubs;

/// <summary>
/// Refuses hub requests from browsers on other sites (feature 014, research R5, spec FR-017). CORS doesn't apply to
/// WebSockets: browsers neither preflight them nor read Access-Control-* headers. They do send <c>Origin</c>, so a
/// request under <see cref="LiveUpdatesSetup.HubsSegment"/> whose <c>Origin</c> isn't on the CORS allow-list gets 403.
/// </summary>
/// <remarks>
/// A request without <c>Origin</c> (not a browser) passes, and still needs a token. A middleware rather than
/// <c>UseWebSockets(AllowedOrigins)</c>, which only checks HTTP upgrade requests, so it can't be proven in tests (the
/// test server hands WebSockets over directly). This is defence in depth: an attacker's page has no token anyway.
/// </remarks>
public static class HubOriginCheck
{
    /// <summary>Adds the check. Place it right after <c>UseCors</c>, before authentication.</summary>
    /// <param name="app">The application.</param>
    /// <returns>The same application.</returns>
    public static WebApplication UseHubOriginCheck(this WebApplication app)
    {
        string[] allowed = app.Services.GetRequiredService<IOptions<UiCorsOptions>>().Value.AllowedOrigins;

        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(LiveUpdatesSetup.HubsSegment),
            branch => branch.Use(async (context, next) =>
            {
                StringValues origin = context.Request.Headers.Origin;
                if (!StringValues.IsNullOrEmpty(origin) && !allowed.Contains(origin.ToString(), StringComparer.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }

                await next(context);
            }));

        return app;
    }
}
