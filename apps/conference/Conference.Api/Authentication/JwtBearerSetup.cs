using Conference.Api.Hubs;
using Conference.Application.Abstractions;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Conference.Api.Authentication;

/// <summary>
/// Configures how incoming access tokens are checked, from the validated <see cref="AuthOptions"/> (research R3).
/// </summary>
/// <param name="authOptions">The Auth settings.</param>
public sealed class JwtBearerSetup(IOptions<AuthOptions> authOptions) : IConfigureNamedOptions<JwtBearerOptions>
{
    /// <summary>How much clock difference between servers is tolerated. The default (5 minutes) would stretch a 15-minute token to 20.</summary>
    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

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
        AuthOptions auth = authOptions.Value;

        // Keep claim names as written in the token ("sub", "role") instead of long XML-namespace names.
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = auth.Issuer,
            ValidateAudience = true,
            ValidAudience = auth.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Convert.FromBase64String(auth.SigningKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "unique_name",
            RoleClaimType = "role",
            ClockSkew = ClockSkew,
        };

        // Browsers can't set headers on a WebSocket, so SignalR's client sends the token as ?access_token=. Read it on
        // the hub's path only: a token in a URL must never authorise a controller (feature 014, research R4).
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
