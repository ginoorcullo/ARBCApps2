using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;

namespace Shared.Api;

/// <summary>
/// Lets the API see the client's real address and scheme behind Render's proxy. Without it, every request seems to come
/// from the proxy, and a limit per client address would count all clients as one.
/// </summary>
/// <remarks>
/// What reaches the app on Render (measured 2026-11-21 with a temporary diagnostic endpoint):
/// <code>
/// client ─► Cloudflare ─► Render's load balancer ─► Render's internal proxy (10.x) ─► app
/// X-Forwarded-For:  &lt;client&gt;, &lt;Cloudflare edge&gt;, &lt;internal proxy 10.x&gt;
/// CF-Connecting-IP: &lt;client&gt;
/// </code>
/// The right-most <c>X-Forwarded-For</c> entry is Render's internal proxy, which varies per request, so it can't
/// identify a client. Counting hops from the right (<c>ForwardLimit = 3</c>) would break, or let clients fake their
/// address, as soon as Render adds or removes a hop.
/// </remarks>
public static class ForwardedHeadersSetup
{
    /// <summary>
    /// The header the client address is read from: set by Cloudflare, which Render puts in front of every
    /// <c>onrender.com</c> service. One value, the client's address.
    /// </summary>
    public const string ClientAddressHeader = "CF-Connecting-IP";

    /// <summary>Configures <see cref="ForwardedHeadersOptions"/> for Render. Pair it with <c>app.UseForwardedHeaders()</c>, first in the pipeline.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddRenderForwardedHeaders(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

            // The client address comes from CF-Connecting-IP, not X-Forwarded-For (see remarks). Cloudflare overwrites
            // any CF-Connecting-IP a client sends, so a client can't pretend to be on another network. X-Forwarded-For is
            // ignored entirely. Without the header (local runs, tests without it), the connection's own address is used.
            options.ForwardedForHeaderName = ClientAddressHeader;
            options.ForwardLimit = 1;

            // Render doesn't publish fixed proxy addresses, so the defaults (loopback only) would ignore every header.
            // Trusting any proxy is safe here only because the service is reachable through Render's proxy alone.
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }
}
