using Microsoft.Extensions.Options;
using Shared.Api;

namespace Shared.UnitTests.Api;

/// <summary>An unsafe or malformed <c>Cors:AllowedOrigins</c> list is refused with a message that names the bad entry.</summary>
public class UiCorsOptionsValidatorTests
{
    private const string Development = "Development";
    private const string Production = "Production";

    private static ValidateOptionsResult Validate(string environment, params string[] origins) =>
        new UiCorsOptionsValidator(new TestHostEnvironment(environment))
            .Validate(Options.DefaultName, new UiCorsOptions { AllowedOrigins = origins });

    [TestCase("*", "wildcards")]
    [TestCase("https://*.example.com", "wildcards")]
    [TestCase("https://app.example.com/path", "an origin only")]
    [TestCase("https://app.example.com/", "an origin only")]
    [TestCase("https://app.example.com?q=1", "an origin only")]
    [TestCase("https://app.example.com#top", "an origin only")]
    [TestCase("ftp://app.example.com", "an absolute http or https address")]
    [TestCase("not a url", "an absolute http or https address")]
    public void MalformedOrigin_IsRefusedEverywhereWithTheReason(string origin, string reason)
    {
        foreach (string environment in new[] { Development, Production })
        {
            ValidateOptionsResult result = Validate(environment, origin);

            Assert.Multiple(() =>
            {
                Assert.That(result.Failed, Is.True, environment);
                Assert.That(result.FailureMessage, Does.Contain("Cors:AllowedOrigins").And.Contain($"'{origin}'").And.Contain(reason));
                Assert.That(result.FailureMessage, Does.Not.Contain("askus").IgnoreCase);
            });
        }
    }

    [TestCase(Development)]
    [TestCase(Production)]
    public void HttpsOrigins_AreAccepted(string environment)
    {
        ValidateOptionsResult result = Validate(environment, "https://app.example.com", "https://app.example.com:8443");

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public void HttpOrigin_IsAcceptedOnlyInDevelopment()
    {
        ValidateOptionsResult production = Validate(Production, "http://localhost:5173");

        Assert.Multiple(() =>
        {
            Assert.That(Validate(Development, "http://localhost:5173").Succeeded, Is.True);
            Assert.That(production.Failed, Is.True);
            Assert.That(production.FailureMessage, Does.Contain("'http://localhost:5173'").And.Contain("https"));
        });
    }

    [Test]
    public void EmptyList_IsRefusedOutsideDevelopment()
    {
        ValidateOptionsResult production = Validate(Production);

        Assert.Multiple(() =>
        {
            Assert.That(Validate(Development).Succeeded, Is.True);
            Assert.That(production.Failed, Is.True);
            Assert.That(production.FailureMessage, Does.Contain("Cors:AllowedOrigins").And.Contain("at least one"));
            Assert.That(production.FailureMessage, Does.Not.Contain("askus").IgnoreCase);
        });
    }

    [Test]
    public void SeveralBadEntries_AreAllReported()
    {
        ValidateOptionsResult result = Validate(Production, "*", "https://app.example.com", "http://app.example.com");

        Assert.Multiple(() =>
        {
            Assert.That(result.Failures, Has.Exactly(2).Items);
            Assert.That(result.FailureMessage, Does.Contain("'*'").And.Contain("'http://app.example.com'"));
        });
    }
}
