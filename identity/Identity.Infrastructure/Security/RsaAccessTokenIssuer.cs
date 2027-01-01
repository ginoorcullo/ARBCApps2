using System.Security.Claims;
using System.Security.Cryptography;
using Identity.Application.Abstractions;
using Identity.Domain.Accounts;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shared.Domain;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Issues the hub's access tokens, signed with identity's private RSA key (RS256). Every API checks them with the public
/// key, so an app can read a token but never make one. The token says who the user is and their role in each app, so
/// requests are checked without a database read.
/// </summary>
/// <param name="options">The Auth settings (signing key, issuer, lifetime).</param>
/// <param name="timeProvider">The clock.</param>
public sealed class RsaAccessTokenIssuer(AuthOptions options, TimeProvider timeProvider) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials = new(ReadKey(options.SigningKey), SecurityAlgorithms.RsaSha256);

    /// <inheritdoc />
    public AccessToken Issue(User user, Guid sessionId)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        DateTime expires = now.AddMinutes(options.AccessTokenMinutes);

        ClaimsIdentity subject = new(
        [
            new Claim(HubClaims.Subject, user.Id.ToString()),
            new Claim(HubClaims.SessionId, sessionId.ToString()),
            new Claim(HubClaims.Username, user.Username),
            new Claim(HubClaims.Name, $"{user.FirstName} {user.LastName}"),
            new Claim(HubClaims.TokenId, Guid.NewGuid().ToString()),
        ]);

        // One claim per app they have a role in, and nothing for the others: no role means no access.
        subject.AddClaims(user.Roles.Select(role => new Claim(HubClaims.RoleFor(role.AppCode), role.RoleName)));

        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = options.Issuer,
            Audience = HubClaims.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = _credentials,
            Subject = subject,
        };

        return new AccessToken(_handler.CreateToken(descriptor), new DateTimeOffset(expires, TimeSpan.Zero));
    }

    /// <summary>
    /// Reads the private key. Its ID is its thumbprint (RFC 7638), which the APIs calculate the same way from the public
    /// key, so they can pick the right key while two are trusted.
    /// </summary>
    private static RsaSecurityKey ReadKey(string signingKey)
    {
        using RSA rsa = RSA.Create();
        rsa.ImportPkcs8PrivateKey(Convert.FromBase64String(signingKey), out _);

        // From the key's numbers instead of the RSA object, because one RSA object can't sign for two requests at once.
        RsaSecurityKey key = new(rsa.ExportParameters(includePrivateParameters: true));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }
}
