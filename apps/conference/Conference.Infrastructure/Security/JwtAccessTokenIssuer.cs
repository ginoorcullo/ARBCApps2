using System.Security.Claims;
using Conference.Application.Abstractions;
using Conference.Domain.Users;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Conference.Infrastructure.Security;

/// <summary>
/// Issues HS256-signed JWT access tokens (research R2–R3). The token carries who the user is (<c>sub</c>), their
/// session (<c>sid</c>) and access level (<c>role</c>), so requests are checked without a database read (FR-009).
/// </summary>
/// <param name="options">The Auth settings (signing key, issuer, audience, lifetime).</param>
/// <param name="timeProvider">The clock.</param>
public sealed class JwtAccessTokenIssuer(AuthOptions options, TimeProvider timeProvider) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials = new(
        new SymmetricSecurityKey(Convert.FromBase64String(options.SigningKey)),
        SecurityAlgorithms.HmacSha256);

    /// <inheritdoc />
    public AccessToken Issue(User user, Guid sessionId)
    {
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        DateTime expires = now.AddMinutes(options.AccessTokenMinutes);

        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = _credentials,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Sid, sessionId.ToString()),
                new Claim("role", user.AccessId.ToString()),
                new Claim(JwtRegisteredClaimNames.UniqueName, user.Username),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
        };

        return new AccessToken(_handler.CreateToken(descriptor), new DateTimeOffset(expires, TimeSpan.Zero));
    }
}
