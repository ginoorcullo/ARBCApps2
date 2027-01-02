using Conference.Api.Hubs;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace Conference.Api.Authentication;

/// <summary>
/// Also takes the access token from the address, for live updates only. How a token is checked doesn't change: that comes
/// from <c>AddHubAuthentication</c>, for every address.
/// </summary>
public sealed class LiveUpdatesTokenSetup : IConfigureNamedOptions<JwtBearerOptions>
{
    /// <inheritdoc />
    public void Configure(string? name, JwtBearerOptions options)
    {
        if (name == JwtBearerDefaults.AuthenticationScheme)
        {
            Configure(options);
        }
    }

    /// <inheritdoc />
    public void Configure(JwtBearerOptions options)
    {
        // Browsers can't set headers on a WebSocket, so SignalR's client sends the token as ?access_token=. Read it on
        // the live-update paths only: a token in a URL must never authorise a controller (feature 014, research R4).
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                string? queryToken = context.Request.Query[LiveUpdatesSetup.AccessTokenQueryKey];
                if (context.Request.Path.StartsWithSegments(LiveUpdatesSetup.HubsSegment) && !string.IsNullOrEmpty(queryToken))
                {
                    context.Token = queryToken;
                }

                return Task.CompletedTask;
            },
        };
    }
}
