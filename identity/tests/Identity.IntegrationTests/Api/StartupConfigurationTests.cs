using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace Identity.IntegrationTests.Api;

/// <summary>
/// The API must refuse to start when a required setting is missing or unsafe. The message names the setting and never
/// shows its value.
/// </summary>
public class StartupConfigurationTests
{
    [Test]
    public void MissingDefaultConnection_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["ConnectionStrings:Default"] = "" });

        Assert.That(message, Does.Contain("ConnectionStrings:Default is not set"));
    }

    [Test]
    public void UnencryptedDefaultConnection_RefusesToStart()
    {
        string message = StartupFailureMessage(new()
        {
            ["ConnectionStrings:Default"] = "Host=localhost;Database=x;Username=x;Password=x;SSL Mode=Disable",
        });

        Assert.That(message, Does.Contain("must use SSL Mode=Require"));
    }

    [Test]
    public void MissingSigningKey_RefusesToStart()
    {
        string message = StartupFailureMessage(new() { ["Auth:SigningKey"] = "" });

        Assert.That(message, Does.Contain("Auth:SigningKey is not set"));
    }

    [TestCase("not base64 at all!")]
    [TestCase("AAAAAAAAAAAAAAAAAAAAAA==")] // Base64, but not a key
    public void SigningKeyThatIsntOne_RefusesToStartWithoutShowingTheValue(string key) =>
        AssertRefusesSigningKey(key, TestSigningKeys.Public, "Auth:SigningKey must be an RSA private key");

    [Test]
    public void PublicKeyAsSigningKey_RefusesToStart() =>
        AssertRefusesSigningKey(TestSigningKeys.Public, TestSigningKeys.Public, "Auth:SigningKey must be an RSA private key");

    [Test]
    public void KeyOfAnotherKind_RefusesToStart()
    {
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        AssertRefusesSigningKey(
            Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey()), TestSigningKeys.Public, "Auth:SigningKey must be an RSA private key");
    }

    [Test]
    public void ShortSigningKey_RefusesToStart()
    {
        (string privateKey, _) = TestSigningKeys.NewPair(1024);

        AssertRefusesSigningKey(privateKey, TestSigningKeys.Public, "Auth:SigningKey must have at least 2048 bits.");
    }

    [Test]
    public void SigningKeyOfAnotherPair_RefusesToStart()
    {
        // Otherwise identity would start, and every API would refuse every token it makes.
        (string privateKey, _) = TestSigningKeys.NewPair(2048);

        AssertRefusesSigningKey(privateKey, TestSigningKeys.Public, "Auth:SigningKey doesn't belong to any key in HubToken:PublicKeys.");
    }

    [Test]
    public async Task SigningKeyOfTheSecondPublicKey_Starts()
    {
        // Two public keys are trusted while the key is being replaced.
        (_, string oldPublicKey) = TestSigningKeys.NewPair(2048);
        using ChangedSettingsApiFactory factory = new(new()
        {
            ["HubToken:PublicKeys:0"] = oldPublicKey,
            ["HubToken:PublicKeys:1"] = TestSigningKeys.Public,
        });
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health", CancellationToken.None);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public void BlankIssuer_RefusesToStart() =>
        Assert.That(StartupFailureMessage(new() { ["HubToken:Issuer"] = " " }), Does.Contain("HubToken:Issuer must not be blank."));

    [Test]
    public void PrivateKeyAsPublicKey_RefusesToStartWithoutShowingTheValue() =>
        AssertRefusesSigningKey(TestSigningKeys.Private, TestSigningKeys.Private, "HubToken:PublicKeys:0 is a private key");

    [TestCase("AccessTokenMinutes", 1, 60)]
    [TestCase("SessionDays", 1, 30)]
    [TestCase("ResetCodeMinutes", 5, 120)]
    [TestCase("MaxFailedSignIns", 1, 20)]
    [TestCase("LockoutMinutes", 1, 1440)]
    [TestCase("MaxResetCodesPerHour", 1, 10)]
    public void NumberOutsideItsRange_RefusesToStart(string setting, int min, int max)
    {
        string tooLow = StartupFailureMessage(new() { [$"Auth:{setting}"] = $"{min - 1}" });
        string tooHigh = StartupFailureMessage(new() { [$"Auth:{setting}"] = $"{max + 1}" });

        Assert.Multiple(() =>
        {
            Assert.That(tooLow, Does.Contain($"Auth:{setting} must be between {min} and {max}."));
            Assert.That(tooHigh, Does.Contain($"Auth:{setting} must be between {min} and {max}."));
        });
    }

    [Test]
    public async Task ValidSettings_Starts()
    {
        using ApiFactory factory = new();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/identity/auth/me", CancellationToken.None);

        // Any answer from the pipeline proves the app started. The profile needs a token, so an anonymous call
        // is refused with 401 before any database access (this factory has no real database).
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    private static void AssertRefusesSigningKey(string signingKey, string publicKey, string expected)
    {
        string message = StartupFailureMessage(new() { ["Auth:SigningKey"] = signingKey, ["HubToken:PublicKeys:0"] = publicKey });

        Assert.Multiple(() =>
        {
            Assert.That(message, Does.Contain(expected));
            Assert.That(message, Does.Not.Contain(signingKey));
            Assert.That(message, Does.Not.Contain(publicKey));
        });
    }

    /// <summary>Starts the API with some settings changed and returns the options-validation messages it fails with.</summary>
    private static string StartupFailureMessage(Dictionary<string, string?> changes, string environment = "Development")
    {
        using ChangedSettingsApiFactory factory = new(changes, environment);

        Exception? exception = null;
        try
        {
            using HttpClient _ = factory.CreateClient();
        }
        catch (Exception caught)
        {
            exception = caught;
        }

        Assert.That(exception, Is.Not.Null, "Expected the API to refuse to start.");

        // Several failing settings arrive as an AggregateException; flatten it to find the validation error.
        // exception is non-null here: the Assert above stops the test otherwise.
        IEnumerable<Exception> candidates = exception is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions
            : [exception!];

        string[] messages = candidates.OfType<OptionsValidationException>().Select(validation => validation.Message).ToArray();
        Assert.That(messages, Is.Not.Empty, $"Expected an OptionsValidationException, got: {exception}");

        return string.Join(Environment.NewLine, messages);
    }

    /// <summary>An <see cref="ApiFactory"/> with some settings replaced, so exactly one is invalid.</summary>
    private sealed class ChangedSettingsApiFactory(Dictionary<string, string?> changes, string environment = "Development")
        : ApiFactory(environment)
    {
        protected override IDictionary<string, string?> Overrides
        {
            get
            {
                IDictionary<string, string?> settings = base.Overrides;
                foreach (KeyValuePair<string, string?> change in changes)
                {
                    settings[change.Key] = change.Value;
                }

                return settings;
            }
        }
    }
}
