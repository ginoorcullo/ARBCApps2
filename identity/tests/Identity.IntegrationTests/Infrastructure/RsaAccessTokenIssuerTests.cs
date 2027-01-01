using System.Security.Claims;
using System.Security.Cryptography;
using Identity.Application.Abstractions;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.Infrastructure.Security;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shared.Api;

namespace Identity.IntegrationTests.Infrastructure;

/// <summary>
/// A token from identity's issuer passes the check that every API uses, <see cref="HubAuthentication"/>. Both sides are
/// the real ones, so they can't drift apart. No database needed.
/// </summary>
public class RsaAccessTokenIssuerTests
{
    private const string Issuer = "arbc-hub-tests";
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private RSA _rsa = null!; // Assigned in OneTimeSetUp before any test runs.
    private AuthOptions _options = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _rsa = RSA.Create(2048);
        _options = new AuthOptions { SigningKey = Convert.ToBase64String(_rsa.ExportPkcs8PrivateKey()), Issuer = Issuer };
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _rsa.Dispose();

    private static User NewUser(params (string AppCode, string RoleName)[] roles)
    {
        User user = User.Create("Ana", "Cruz", "ana@example.com", "ana", "hash").Value;
        foreach ((string appCode, string roleName) in roles)
        {
            user.GiveRole(new App(appCode, appCode).AddRole(roleName, roleName));
        }

        return user;
    }

    private AccessToken Issue(User user, Guid? sessionId = null, TimeProvider? time = null) =>
        new RsaAccessTokenIssuer(_options, time ?? TimeProvider.System).Issue(user, sessionId ?? Guid.CreateVersion7());

    /// <summary>Checks a token the way an API with the code <paramref name="appCode"/> does.</summary>
    private async Task<AuthenticateResult> CheckAsync(string token, string appCode, RSA? trusted = null)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HubToken:Issuer"] = Issuer,
                ["HubToken:PublicKeys:0"] = Convert.ToBase64String((trusted ?? _rsa).ExportSubjectPublicKeyInfo()),
            })
            .Build();
        ServiceCollection services = new();
        services.AddLogging();
        services.AddHubAuthentication(configuration, appCode);
        await using ServiceProvider provider = services.BuildServiceProvider();

        DefaultHttpContext context = new() { RequestServices = provider };
        context.Request.Headers.Authorization = $"Bearer {token}";
        return await context.AuthenticateAsync();
    }

    [Test]
    public async Task Token_IsAcceptedByEveryApp_WithThatAppsRoleOnly()
    {
        AccessToken token = Issue(NewUser(("conference", "Host"), ("hub", "Admin")));

        ClaimsPrincipal? inConference = (await CheckAsync(token.Value, "conference")).Principal;
        ClaimsPrincipal? inHub = (await CheckAsync(token.Value, "hub")).Principal;
        ClaimsPrincipal? inHymns = (await CheckAsync(token.Value, "hymns")).Principal;

        Assert.Multiple(() =>
        {
            Assert.That(inConference?.IsInRole("Host"), Is.True);
            Assert.That(inConference?.IsInRole("Admin"), Is.False);
            Assert.That(inHub?.IsInRole("Admin"), Is.True);
            Assert.That(inHub?.IsInRole("Host"), Is.False);
            Assert.That(inHymns?.Identity?.IsAuthenticated, Is.True);
            Assert.That(inHymns?.IsInRole("Admin"), Is.False);
            Assert.That(inHymns?.IsInRole("Host"), Is.False);
        });
    }

    [Test]
    public async Task Token_SignedWithAnotherKey_IsRefused()
    {
        using RSA other = RSA.Create(2048);

        AuthenticateResult result = await CheckAsync(Issue(NewUser()).Value, "hub", trusted: other);

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public void Token_HasExactlyTheClaimsOfTheContract()
    {
        User user = NewUser(("conference", "Host"), ("hub", "Admin"));
        Guid sessionId = Guid.CreateVersion7();

        JsonWebToken jwt = new(Issue(user, sessionId).Value);

        // Written out instead of taken from HubClaims: every app reads these names, so a changed one must fail here.
        Assert.Multiple(() =>
        {
            Assert.That(
                jwt.Claims.Select(claim => claim.Type),
                Is.EquivalentTo(new[]
                {
                    "iss", "aud", "sub", "sid", "unique_name", "name", "role.conference", "role.hub", "iat", "nbf", "exp", "jti",
                }));
            Assert.That(jwt.Issuer, Is.EqualTo(Issuer));
            Assert.That(jwt.Audiences, Is.EqualTo(new[] { "arbc-hub" }));
            Assert.That(jwt.GetClaim("sub").Value, Is.EqualTo(user.Id.ToString()));
            Assert.That(jwt.GetClaim("sid").Value, Is.EqualTo(sessionId.ToString()));
            Assert.That(jwt.GetClaim("unique_name").Value, Is.EqualTo("ana"));
            Assert.That(jwt.GetClaim("name").Value, Is.EqualTo("Ana Cruz"));
            Assert.That(jwt.GetClaim("role.conference").Value, Is.EqualTo("Host"));
            Assert.That(jwt.GetClaim("role.hub").Value, Is.EqualTo("Admin"));
        });
    }

    [Test]
    public void SomeoneWithoutARole_GetsATokenWithoutARoleClaim()
    {
        JsonWebToken jwt = new(Issue(NewUser()).Value);

        Assert.That(jwt.Claims.Select(claim => claim.Type), Has.None.StartsWith("role"));
    }

    [Test]
    public void Token_IsRs256_AndNamesItsKeyByThumbprint()
    {
        // The thumbprint calculated from the public key alone, which is all that an API has.
        RsaSecurityKey publicKey = new(_rsa.ExportParameters(includePrivateParameters: false));

        JsonWebToken jwt = new(Issue(NewUser()).Value);

        Assert.Multiple(() =>
        {
            Assert.That(jwt.Alg, Is.EqualTo("RS256"));
            Assert.That(jwt.Kid, Is.EqualTo(Base64UrlEncoder.Encode(publicKey.ComputeJwkThumbprint())));
        });
    }

    [Test]
    public void Token_ExpiresAfter15Minutes()
    {
        AccessToken token = Issue(NewUser(), time: new FixedTimeProvider(Now));

        JsonWebToken jwt = new(token.Value);
        Assert.Multiple(() =>
        {
            Assert.That(token.ExpiresAt, Is.EqualTo(Now.AddMinutes(15)));
            Assert.That(new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero), Is.EqualTo(Now.AddMinutes(15)));
            Assert.That(new DateTimeOffset(jwt.ValidFrom, TimeSpan.Zero), Is.EqualTo(Now));
            Assert.That(new DateTimeOffset(jwt.IssuedAt, TimeSpan.Zero), Is.EqualTo(Now));
        });
    }

    [Test]
    public async Task ManyTokensAtTheSameTime_AreAllValid()
    {
        // One issuer serves every request, and an RSA object can't sign for two at once.
        RsaAccessTokenIssuer issuer = new(_options, TimeProvider.System);
        User user = NewUser(("conference", "Host"));

        string[] tokens = await Task.WhenAll(
            Enumerable.Range(0, 64).Select(_ => Task.Run(() => issuer.Issue(user, Guid.CreateVersion7()).Value)));

        foreach (string token in tokens)
        {
            Assert.That((await CheckAsync(token, "conference")).Succeeded, Is.True);
        }
    }
}
