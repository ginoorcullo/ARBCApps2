using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shared.Api;

namespace Shared.UnitTests.Api;

/// <summary>
/// Sends tokens through the registered sign-in check, the way a request does, but without a web server. The tokens are
/// written here with plain claim names, not with <c>HubClaims</c>, so these tests also notice a changed name.
/// </summary>
public class HubAuthenticationTests
{
    private const string Issuer = "arbc-hub-tests";
    private const string Audience = "arbc-hub";
    private const string UserId = "6f0c1d9e-3c0f-4a53-9d0c-5b1a4f1f2b3c";

    private RSA _key = null!;
    private RSA _otherKey = null!;

    [OneTimeSetUp]
    public void CreateKeys()
    {
        _key = RSA.Create(2048);
        _otherKey = RSA.Create(2048);
    }

    [OneTimeTearDown]
    public void DisposeKeys()
    {
        _key.Dispose();
        _otherKey.Dispose();
    }

    // --- Accepted ---

    [Test]
    public async Task GoodToken_IsAccepted()
    {
        AuthenticateResult result = await CheckAsync(CreateToken(_key));

        Assert.That(result.Succeeded, Is.True, result.Failure?.Message);
        Assert.Multiple(() =>
        {
            Assert.That(result.Principal!.Identity!.Name, Is.EqualTo("ana"));
            // Under its own name, not a long XML-namespace one: the audit columns are filled from it.
            Assert.That(result.Principal.FindFirstValue("sub"), Is.EqualTo(UserId));
            Assert.That(result.Principal.FindFirstValue("name"), Is.EqualTo("Ana Cruz"));
        });
    }

    [Test]
    public async Task WhileTwoKeysAreTrusted_TokensOfBothAreAccepted()
    {
        RSA[] trusted = [_key, _otherKey];

        AuthenticateResult first = await CheckAsync(CreateToken(_key), trusted);
        AuthenticateResult second = await CheckAsync(CreateToken(_otherKey), trusted);

        Assert.Multiple(() =>
        {
            Assert.That(first.Succeeded, Is.True, first.Failure?.Message);
            Assert.That(second.Succeeded, Is.True, second.Failure?.Message);
        });
    }

    [Test]
    public async Task JustExpired_IsAccepted()
    {
        // Within the 30 seconds that allow for clock differences.
        AuthenticateResult result = await CheckAsync(CreateToken(_key, expiresIn: TimeSpan.FromSeconds(-5)));

        Assert.That(result.Succeeded, Is.True, result.Failure?.Message);
    }

    // --- Refused ---

    [Test]
    public async Task ExpiredByMoreThan30Seconds_IsRefused()
    {
        AuthenticateResult result = await CheckAsync(CreateToken(_key, expiresIn: TimeSpan.FromSeconds(-35)));

        AssertRefused<SecurityTokenExpiredException>(result);
    }

    [Test]
    public async Task WithoutAnEndTime_IsRefused()
    {
        string token = CreateToken(_key, change: descriptor => descriptor.Expires = null, setDefaultTimes: false);

        AssertRefused<SecurityTokenNoExpirationException>(await CheckAsync(token));
    }

    [Test]
    public async Task KeyThatWasRemovedFromTheList_IsRefused()
    {
        string token = CreateToken(_key);

        AuthenticateResult before = await CheckAsync(token, _key, _otherKey);
        AuthenticateResult after = await CheckAsync(token, _otherKey);

        Assert.That(before.Succeeded, Is.True, before.Failure?.Message);
        AssertRefused<SecurityTokenSignatureKeyNotFoundException>(after);
    }

    [Test]
    public async Task ForeignKeyThatClaimsToBeOurs_IsRefused()
    {
        // The header names the trusted key, but another one signed it.
        string token = CreateToken(_otherKey, keyId: ThumbprintOf(_key));

        AssertRefused<SecurityTokenInvalidSignatureException>(await CheckAsync(token));
    }

    [Test]
    public async Task OtherIssuer_IsRefused()
    {
        // For example a token from the testing services, used in production.
        string token = CreateToken(_key, change: descriptor => descriptor.Issuer = "arbc-hub-elsewhere");

        AssertRefused<SecurityTokenInvalidIssuerException>(await CheckAsync(token));
    }

    [Test]
    public async Task OtherAudience_IsRefused()
    {
        string token = CreateToken(_key, change: descriptor => descriptor.Audience = "something-else");

        AssertRefused<SecurityTokenInvalidAudienceException>(await CheckAsync(token));
    }

    [Test]
    public async Task ChangedRole_IsRefused()
    {
        string[] parts = CreateToken(_key, ("role.conference", "Host")).Split('.');
        string payload = Base64UrlEncoder.Decode(parts[1]);
        string changed = payload.Replace("\"Host\"", "\"Admin\"", StringComparison.Ordinal);
        Assert.That(changed, Is.Not.EqualTo(payload));

        AuthenticateResult result = await CheckAsync($"{parts[0]}.{Base64UrlEncoder.Encode(changed)}.{parts[2]}");

        AssertRefused<SecurityTokenInvalidSignatureException>(result);
    }

    [Test]
    public async Task UnsignedToken_IsRefused()
    {
        string payload = CreateToken(_key).Split('.')[1];
        string header = Base64UrlEncoder.Encode("""{"alg":"none","typ":"JWT"}""");

        AssertRefused<SecurityTokenInvalidSignatureException>(await CheckAsync($"{header}.{payload}."));
    }

    [Test]
    public async Task SharedSecretMadeFromThePublicKey_IsRefused()
    {
        // Everyone can know the public key. If it also worked as an HS256 secret, everyone could sign tokens.
        SymmetricSecurityKey secret = new(_key.ExportSubjectPublicKeyInfo()) { KeyId = ThumbprintOf(_key) };
        string token = CreateToken(new SigningCredentials(secret, SecurityAlgorithms.HmacSha256));
        // The token is fine in itself: whoever trusts that secret accepts it.
        TokenValidationResult withTheSecret = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = Issuer,
            ValidAudience = Audience,
            IssuerSigningKey = secret,
        });
        Assert.That(withTheSecret.IsValid, Is.True, withTheSecret.Exception?.Message);

        AssertRefused<SecurityTokenInvalidSignatureException>(await CheckAsync(token));
    }

    [TestCase(SecurityAlgorithms.RsaSha512)]
    [TestCase(SecurityAlgorithms.RsaSsaPssSha256)]
    public async Task OtherAlgorithmWithTheRightKey_IsRefused(string algorithm)
    {
        RsaSecurityKey key = new(_key) { KeyId = ThumbprintOf(_key) };

        AuthenticateResult result = await CheckAsync(CreateToken(new SigningCredentials(key, algorithm)));

        // The library reports an algorithm that isn't allowed as a signature it couldn't check.
        AssertRefused<SecurityTokenInvalidSignatureException>(result);
    }

    [Test]
    public async Task NoToken_IsNoSignIn()
    {
        AuthenticateResult result = await CheckAsync(token: null);

        Assert.That(result.None, Is.True);
    }

    // --- Roles ---

    [Test]
    public async Task EachApp_SeesOnlyItsOwnRole()
    {
        string token = CreateToken(_key, ("role.conference", "Host"), ("role.hymns", "Admin"));

        ClaimsPrincipal inConference = (await CheckAsync(token, appCode: "conference")).Principal!;
        ClaimsPrincipal inHymns = (await CheckAsync(token, appCode: "hymns")).Principal!;

        Assert.Multiple(() =>
        {
            Assert.That(inConference.IsInRole("Host"), Is.True);
            Assert.That(inConference.IsInRole("Admin"), Is.False);
            Assert.That(inHymns.IsInRole("Admin"), Is.True);
            Assert.That(inHymns.IsInRole("Host"), Is.False);
        });
    }

    [TestCase("role.hymns")]
    [TestCase("role")]
    [TestCase("role.conference.old")]
    [TestCase(ClaimTypes.Role)]
    public async Task RoleUnderAnotherName_GivesNoRoleHere(string claim)
    {
        AuthenticateResult result = await CheckAsync(CreateToken(_key, (claim, "Admin")));

        Assert.That(result.Succeeded, Is.True, result.Failure?.Message);
        Assert.That(result.Principal!.IsInRole("Admin"), Is.False);
    }

    // --- Registration ---

    [Test]
    public void KeyIds_AreTheThumbprintsOfTheKeys()
    {
        using ServiceProvider provider = BuildProvider("conference", _key, _otherKey);

        IEnumerable<string> keyIds = BearerOptionsOf(provider).TokenValidationParameters.IssuerSigningKeys
            .Select(key => key.KeyId);

        Assert.That(keyIds, Is.EqualTo(new[] { ThumbprintOf(_key), ThumbprintOf(_otherKey) }));
    }

    [Test]
    public void Keys_AreNeverFetchedFromAnotherService()
    {
        using ServiceProvider provider = BuildProvider("conference", _key);

        // This is what downloads keys from an address, when there is one.
        Assert.That(BearerOptionsOf(provider).ConfigurationManager, Is.Null);
    }

    [Test]
    public void GoodSettings_PassTheStartupCheck()
    {
        using ServiceProvider provider = BuildProvider("conference", _key);

        // The host calls this validator when it starts.
        Assert.DoesNotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    [Test]
    public void BadSettings_StopTheStart()
    {
        using ServiceProvider provider = BuildProvider(
            "conference",
            new Dictionary<string, string?> { ["HubToken:PublicKeys:0"] = "not-a-key" });

        OptionsValidationException? refused = Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IStartupValidator>().Validate());

        Assert.That(refused?.Message, Does.Contain("HubToken:Issuer").And.Contain("HubToken:PublicKeys:0"));
    }

    [Test]
    public void BlankAppCode_Throws()
    {
        Assert.That(
            () => new ServiceCollection().AddHubAuthentication(new ConfigurationBuilder().Build(), " "),
            Throws.InstanceOf<ArgumentException>());
    }

    // --- Helpers ---

    private static ServiceProvider BuildProvider(string appCode, params RSA[] trustedKeys)
    {
        Dictionary<string, string?> settings = new() { ["HubToken:Issuer"] = Issuer };
        for (int index = 0; index < trustedKeys.Length; index++)
        {
            settings[$"HubToken:PublicKeys:{index}"] = Convert.ToBase64String(trustedKeys[index].ExportSubjectPublicKeyInfo());
        }

        return BuildProvider(appCode, settings);
    }

    private static ServiceProvider BuildProvider(string appCode, Dictionary<string, string?> settings)
    {
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(configuration)
            .AddHubAuthentication(configuration, appCode)
            .BuildServiceProvider();
    }

    private static JwtBearerOptions BearerOptionsOf(ServiceProvider provider) =>
        provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

    /// <summary>Checks a token in the app <c>conference</c>, which trusts <see cref="_key"/> unless told otherwise.</summary>
    private Task<AuthenticateResult> CheckAsync(string? token, params RSA[] trustedKeys) =>
        CheckAsync(token, "conference", trustedKeys);

    private async Task<AuthenticateResult> CheckAsync(string? token, string appCode, params RSA[] trustedKeys)
    {
        await using ServiceProvider provider = BuildProvider(appCode, trustedKeys.Length == 0 ? [_key] : trustedKeys);
        DefaultHttpContext context = new() { RequestServices = provider };
        if (token is not null)
        {
            context.Request.Headers.Authorization = $"Bearer {token}";
        }

        // Without a scheme name, so this also needs the hub's token to be the app's default way to sign in.
        return await context.AuthenticateAsync();
    }

    private static void AssertRefused<TException>(AuthenticateResult result)
        where TException : Exception
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Succeeded, Is.False);
            // The exact reason, so a test can't pass because the token is bad in some other way.
            Assert.That(result.Failure, Is.TypeOf<TException>());
        });
    }

    private static string CreateToken(RSA key, params (string Name, string Value)[] roles) =>
        CreateToken(CredentialsOf(key), roles);

    private static string CreateToken(
        RSA key,
        string? keyId = null,
        TimeSpan? expiresIn = null,
        Action<SecurityTokenDescriptor>? change = null,
        bool setDefaultTimes = true) =>
        CreateToken(CredentialsOf(key, keyId), [], expiresIn, change, setDefaultTimes);

    private static SigningCredentials CredentialsOf(RSA key, string? keyId = null) =>
        new(new RsaSecurityKey(key) { KeyId = keyId ?? ThumbprintOf(key) }, SecurityAlgorithms.RsaSha256);

    private static string CreateToken(
        SigningCredentials credentials,
        (string Name, string Value)[]? roles = null,
        TimeSpan? expiresIn = null,
        Action<SecurityTokenDescriptor>? change = null,
        bool setDefaultTimes = true)
    {
        DateTime expires = DateTime.UtcNow.Add(expiresIn ?? TimeSpan.FromMinutes(15));
        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = expires.AddMinutes(-15),
            NotBefore = expires.AddMinutes(-15),
            Expires = expires,
            SigningCredentials = credentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = UserId,
                ["unique_name"] = "ana",
                ["name"] = "Ana Cruz",
            },
        };
        foreach ((string name, string value) in roles ?? [])
        {
            descriptor.Claims[name] = value;
        }

        change?.Invoke(descriptor);
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = setDefaultTimes }.CreateToken(descriptor);
    }

    /// <summary>
    /// The key's thumbprint, calculated from RFC 7638's text instead of the token library's method: SHA-256 of the public
    /// values as JSON, in alphabetical order and without spaces.
    /// </summary>
    private static string ThumbprintOf(RSA key)
    {
        RSAParameters values = key.ExportParameters(includePrivateParameters: false);
        string json = JsonSerializer.Serialize(new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["e"] = Base64UrlEncoder.Encode(values.Exponent),
            ["kty"] = "RSA",
            ["n"] = Base64UrlEncoder.Encode(values.Modulus),
        });
        return Base64UrlEncoder.Encode(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }
}
