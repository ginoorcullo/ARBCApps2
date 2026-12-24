using Conference.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace Conference.IntegrationTests.Infrastructure;

/// <summary>Unit tests for the connection-setting checks. No database or Docker needed.</summary>
public class DatabaseOptionsTests
{
    private const string NotSet =
        "ConnectionStrings:Default is not set. Set it with dotnet user-secrets (local) or the ConnectionStrings__Default environment variable (hosted).";

    private const string NotValid = "ConnectionStrings:Default is not a valid PostgreSQL connection string.";

    private const string NeedsSsl = "ConnectionStrings:Default must use SSL Mode=Require (or VerifyCA/VerifyFull).";

    private const string Secret = "S3cretP@ss";

    private static string ConnectionString(string sslPart) =>
        $"Host=ep-test-pooler.eu-central-1.aws.neon.tech;Database=app;Username=app;Password={Secret}{sslPart}";

    private static ValidateOptionsResult Validate(string? connectionString) =>
        new DatabaseOptionsValidator().Validate(Options.DefaultName, new DatabaseOptions { ConnectionString = connectionString });

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void MissingOrBlank_FailsWithNotSetMessage(string? value)
    {
        ValidateOptionsResult result = Validate(value);

        Assert.Multiple(() =>
        {
            Assert.That(result.Failed, Is.True);
            Assert.That(result.FailureMessage, Is.EqualTo(NotSet));
        });
    }

    [Test]
    public void Unparseable_FailsWithNotValidMessage()
    {
        ValidateOptionsResult result = Validate("not a connection string ===");

        Assert.Multiple(() =>
        {
            Assert.That(result.Failed, Is.True);
            Assert.That(result.FailureMessage, Is.EqualTo(NotValid));
        });
    }

    [TestCase(";SSL Mode=Disable")]
    [TestCase(";SSL Mode=Allow")]
    [TestCase(";SSL Mode=Prefer")]
    [TestCase("")]
    public void EncryptionNotRequired_FailsWithSslMessage(string sslPart)
    {
        ValidateOptionsResult result = Validate(ConnectionString(sslPart));

        Assert.Multiple(() =>
        {
            Assert.That(result.Failed, Is.True);
            Assert.That(result.FailureMessage, Is.EqualTo(NeedsSsl));
            Assert.That(result.FailureMessage, Does.Not.Contain(Secret));
        });
    }

    [TestCase(";SSL Mode=Require")]
    [TestCase(";SSL Mode=VerifyCA")]
    [TestCase(";SSL Mode=VerifyFull")]
    public void EncryptionRequired_Passes(string sslPart)
    {
        ValidateOptionsResult result = Validate(ConnectionString(sslPart));

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public void UnparseableWithSecret_MessageNeverContainsSecret()
    {
        ValidateOptionsResult result = Validate($"Password={Secret};this is ==== broken");

        Assert.That(result.FailureMessage, Does.Not.Contain(Secret));
    }
}
