using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Shared.Api;

namespace Shared.UnitTests.Api;

/// <summary>
/// Unsafe or unreadable <c>HubToken</c> settings are refused with a message that names the setting and never shows its
/// value. All keys are made while the tests run.
/// </summary>
public class HubTokenOptionsValidatorTests
{
    private const string Issuer = "arbc-hub-tests";
    private const string NotAPublicKey = "must be an RSA public key";
    private const string PrivateKey = "is a private key";
    private const string TooShort = "must have at least 2048 bits";

    private static readonly string GoodKey = PublicKeyOf(2048);

    private static ValidateOptionsResult Validate(string? issuer, params string?[] publicKeys) =>
        new HubTokenOptionsValidator().Validate(
            Options.DefaultName,
            new HubTokenOptions { Issuer = issuer!, PublicKeys = publicKeys! });

    private static string PublicKeyOf(int bits)
    {
        using RSA rsa = RSA.Create(bits);
        return Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
    }

    [Test]
    public void GoodSettings_AreAccepted()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Validate(Issuer, GoodKey).Succeeded, Is.True);
            Assert.That(Validate(Issuer, GoodKey, PublicKeyOf(3072)).Succeeded, Is.True, "two keys, while one is replaced");
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void BlankIssuer_IsRefused(string? issuer)
    {
        ValidateOptionsResult result = Validate(issuer, GoodKey);

        Assert.That(result.Failures, Is.EqualTo(new[] { "HubToken:Issuer must not be blank." }));
    }

    [Test]
    public void EmptyList_IsRefused()
    {
        AssertOnlyFailure(Validate(Issuer), "HubToken:PublicKeys ", "at least one key");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not-base64!")]
    [TestCase("bm90IGEga2V5")] // Base64 of "not a key"
    public void EntryThatIsNoKey_IsRefused(string? entry)
    {
        AssertOnlyFailure(Validate(Issuer, [entry]), "HubToken:PublicKeys:0 ", NotAPublicKey);
    }

    [Test]
    public void PublicKeyInAnotherForm_IsRefused()
    {
        using RSA rsa = RSA.Create(2048);
        byte[] standardForm = rsa.ExportSubjectPublicKeyInfo();

        AssertRefusedWithoutTheValue(Convert.ToBase64String(rsa.ExportRSAPublicKey()), NotAPublicKey);
        AssertRefusedWithoutTheValue(rsa.ExportSubjectPublicKeyInfoPem(), NotAPublicKey);
        AssertRefusedWithoutTheValue(Convert.ToBase64String([.. standardForm, 0]), NotAPublicKey);
    }

    [Test]
    public void KeyOfAnotherKind_IsRefused()
    {
        using ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        AssertRefusedWithoutTheValue(Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo()), NotAPublicKey);
    }

    [Test]
    public void ShortKey_IsRefused()
    {
        AssertRefusedWithoutTheValue(PublicKeyOf(1024), TooShort);
    }

    [Test]
    public void PrivateKey_IsRefusedAsSuch()
    {
        using RSA rsa = RSA.Create(2048);

        AssertRefusedWithoutTheValue(Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()), PrivateKey);
        AssertRefusedWithoutTheValue(Convert.ToBase64String(rsa.ExportRSAPrivateKey()), PrivateKey);
    }

    [Test]
    public void SeveralProblems_AreAllReported()
    {
        using RSA rsa = RSA.Create(2048);

        ValidateOptionsResult result = Validate(
            issuer: "",
            "not-base64!",
            GoodKey,
            PublicKeyOf(1024),
            Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()));

        string[] failures = [.. result.Failures ?? []];
        Assert.That(failures, Has.Length.EqualTo(4));
        Assert.Multiple(() =>
        {
            Assert.That(failures[0], Does.StartWith("HubToken:Issuer "));
            Assert.That(failures[1], Does.StartWith($"HubToken:PublicKeys:0 {NotAPublicKey}"));
            Assert.That(failures[2], Does.StartWith($"HubToken:PublicKeys:2 {TooShort}"));
            Assert.That(failures[3], Does.StartWith($"HubToken:PublicKeys:3 {PrivateKey}"));
        });
    }

    private static void AssertRefusedWithoutTheValue(string entry, string reason)
    {
        // After a good key, so the message has to name the right entry.
        ValidateOptionsResult result = Validate(Issuer, GoodKey, entry);

        AssertOnlyFailure(result, "HubToken:PublicKeys:1 ", reason);
        // Any longer piece of the value counts as showing it.
        Assert.That(result.FailureMessage, Does.Not.Contain(entry[..12]).And.Not.Contain(entry[^12..]));
    }

    private static void AssertOnlyFailure(ValidateOptionsResult result, string setting, string reason)
    {
        Assert.That(result.Failed, Is.True);
        Assert.That(result.Failures?.ToArray(), Has.Length.EqualTo(1));
        Assert.That(result.FailureMessage, Does.StartWith(setting).And.Contain(reason));
    }
}
