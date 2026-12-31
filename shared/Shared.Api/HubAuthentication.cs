using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Shared.Domain;

namespace Shared.Api;

/// <summary>Sets up how an API checks the access tokens that identity signs.</summary>
public static class HubAuthentication
{
    /// <summary>
    /// How long a token still counts after its end time, to allow for clock differences between servers. The default of
    /// 5 minutes would stretch a 15-minute token to 20.
    /// </summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Accepts the hub's access tokens (<c>Authorization: Bearer ...</c>) and stops the app from starting when the
    /// <c>HubToken</c> settings are bad (<see cref="HubTokenOptionsValidator"/>). Tokens are checked with the public keys
    /// from the settings, so this never contacts identity or any other service.
    /// </summary>
    /// <remarks>
    /// The app still calls <c>AddAuthorization</c> with its own policies. <c>RequireRole</c> and <c>IsInRole</c> see the
    /// person's role in this app only. Someone with a role in other apps alone is signed in, but has no role here.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The app configuration.</param>
    /// <param name="appCode">The app's code, for example <c>conference</c>. Its role is read from <c>role.conference</c>.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="ArgumentException"><paramref name="appCode"/> is blank.</exception>
    public static IServiceCollection AddHubAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        string appCode)
    {
        string roleClaim = HubClaims.RoleFor(appCode);

        services.AddOptions<HubTokenOptions>()
            .Bind(configuration.GetSection(HubTokenOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<HubTokenOptions>, HubTokenOptionsValidator>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        // Reads the checked options, not raw configuration, so a bad key gives the validator's message.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<HubTokenOptions>>((bearer, hubToken) => Configure(bearer, hubToken.Value, roleClaim));

        return services;
    }

    private static void Configure(JwtBearerOptions bearer, HubTokenOptions hubToken, string roleClaim)
    {
        // Keep claim names as written in the token ("sub") instead of long XML-namespace names.
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = hubToken.Issuer,
            ValidateAudience = true,
            ValidAudience = HubClaims.Audience,
            ValidateLifetime = true,
            ClockSkew = ClockTolerance,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = hubToken.PublicKeys.Select(ToSecurityKey).ToArray(),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            NameClaimType = HubClaims.Username,
            RoleClaimType = roleClaim,
        };
    }

    /// <summary>
    /// Reads a public key. Its ID is its thumbprint (RFC 7638), which identity calculates the same way for the token's
    /// <c>kid</c>, so there is no separate ID to configure and mix up.
    /// </summary>
    private static RsaSecurityKey ToSecurityKey(string publicKey)
    {
        using RSA rsa = RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);

        RsaSecurityKey key = new(rsa.ExportParameters(includePrivateParameters: false));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }
}
