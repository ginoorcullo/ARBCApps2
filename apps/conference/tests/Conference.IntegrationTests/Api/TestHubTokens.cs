using System.Security.Cryptography;
using Conference.Domain.References;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shared.Domain;

namespace Conference.IntegrationTests.Api;

/// <summary>
/// Access tokens like the ones identity signs, so tests need no identity service. The key pair is made once, when the tests
/// start, so no key is ever in a file. <see cref="ApiFactory"/> gives the API its public half.
/// </summary>
public static class TestHubTokens
{
    /// <summary>The name of the hub in tests, so a token from a real hub would be refused.</summary>
    public const string Issuer = "arbc-hub-tests";

    private const string DefaultName = "Ana Cruz";

    private static readonly RSA Key = RSA.Create(2048);

    /// <summary>The public key, as <c>HubToken:PublicKeys</c> wants it.</summary>
    public static string PublicKey { get; } = Convert.ToBase64String(Key.ExportSubjectPublicKeyInfo());

    /// <summary>Issues a token for someone with a role in Conference.</summary>
    /// <param name="role">Their role in Conference.</param>
    /// <param name="userId">Their account's ID; a new one when left out.</param>
    /// <param name="name">Their first and last name.</param>
    /// <returns>The signed token.</returns>
    public static string Issue(AccessId role, Guid? userId = null, string name = DefaultName) =>
        Issue(role.ToString(), userId, name);

    /// <summary>Issues any token, also one that Conference must refuse.</summary>
    /// <param name="role">The text in Conference's role claim, or null for someone without a role in Conference.</param>
    /// <param name="userId">The account's ID; a new one when left out.</param>
    /// <param name="name">First and last name.</param>
    /// <param name="validFor">How long the token is valid from now; negative for one that is over. 15 minutes by default.</param>
    /// <param name="issuer">The hub that made the token.</param>
    /// <param name="key">The key to sign with, when it shouldn't be the one the API trusts.</param>
    /// <param name="otherApp">A role in another app, as its code and the role.</param>
    /// <returns>The signed token.</returns>
    public static string Issue(
        string? role,
        Guid? userId = null,
        string name = DefaultName,
        TimeSpan? validFor = null,
        string issuer = Issuer,
        RSA? key = null,
        (string Code, string Role)? otherApp = null)
    {
        DateTime expires = DateTime.UtcNow.Add(validFor ?? TimeSpan.FromMinutes(15));
        Dictionary<string, object> claims = new()
        {
            [HubClaims.Subject] = (userId ?? Guid.NewGuid()).ToString(),
            [HubClaims.SessionId] = Guid.NewGuid().ToString(),
            [HubClaims.Username] = "ana",
            [HubClaims.Name] = name,
            [HubClaims.TokenId] = Guid.NewGuid().ToString(),
        };
        if (role is not null)
        {
            claims[HubClaims.RoleFor("conference")] = role;
        }

        if (otherApp is (string code, string otherRole))
        {
            claims[HubClaims.RoleFor(code)] = otherRole;
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = HubClaims.Audience,
            // Counted back from the end, so a token that is over still starts before it ends.
            IssuedAt = expires.AddMinutes(-15),
            NotBefore = expires.AddMinutes(-15),
            Expires = expires,
            SigningCredentials = CredentialsOf(key ?? Key),
            Claims = claims,
        });
    }

    private static SigningCredentials CredentialsOf(RSA rsa)
    {
        RsaSecurityKey key = new(rsa.ExportParameters(includePrivateParameters: true));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
    }
}
