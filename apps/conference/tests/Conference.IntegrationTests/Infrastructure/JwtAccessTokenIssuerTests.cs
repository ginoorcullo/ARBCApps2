using Conference.Application.Abstractions;
using Conference.Domain.References;
using Conference.Domain.Users;
using Conference.Infrastructure.Security;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Conference.IntegrationTests.Infrastructure;

/// <summary>The access token carries the right claims, lifetime and signature (research R2–R3).</summary>
public class JwtAccessTokenIssuerTests
{
    private static readonly byte[] KeyBytes = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly AuthOptions Options = new() { SigningKey = Convert.ToBase64String(KeyBytes) };

    private static (AccessToken Token, User User, Guid SessionId) Issue()
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "ana", AccessId.Host, "hash").Value;
        Guid sessionId = Guid.CreateVersion7();
        AccessToken token = new JwtAccessTokenIssuer(Options, new FixedTimeProvider(Now)).Issue(user, sessionId);
        return (token, user, sessionId);
    }

    [Test]
    public async Task Token_ValidatesWithTheSameKeyIssuerAndAudience()
    {
        (AccessToken token, _, _) = Issue();

        TokenValidationResult result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, new TokenValidationParameters
        {
            ValidIssuer = Options.Issuer,
            ValidAudience = Options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(KeyBytes),
            // The token was issued at a fixed past time, so only the signature, issuer and audience are checked here.
            ValidateLifetime = false,
        });

        Assert.That(result.IsValid, Is.True, result.Exception?.Message);
    }

    [Test]
    public void Token_IsHs256WithTheExpectedClaims()
    {
        (AccessToken token, User user, Guid sessionId) = Issue();

        JsonWebToken jwt = new(token.Value);
        Assert.Multiple(() =>
        {
            Assert.That(jwt.Alg, Is.EqualTo(SecurityAlgorithms.HmacSha256));
            Assert.That(jwt.GetClaim("sub").Value, Is.EqualTo(user.Id.ToString()));
            Assert.That(jwt.GetClaim("sid").Value, Is.EqualTo(sessionId.ToString()));
            Assert.That(jwt.GetClaim("role").Value, Is.EqualTo("Host"));
            Assert.That(jwt.GetClaim("unique_name").Value, Is.EqualTo("ana"));
            Assert.That(jwt.TryGetClaim("jti", out _), Is.True);
        });
    }

    [Test]
    public void Token_ExpiresAfter15Minutes()
    {
        (AccessToken token, _, _) = Issue();

        JsonWebToken jwt = new(token.Value);
        Assert.Multiple(() =>
        {
            Assert.That(token.ExpiresAt, Is.EqualTo(Now.AddMinutes(15)));
            Assert.That(new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero), Is.EqualTo(Now.AddMinutes(15)));
        });
    }
}
