using System.Security.Cryptography;
using System.Text.Json;
using Identity.Api.Commands;

namespace Identity.IntegrationTests.Api.Commands;

/// <summary>The <c>new-signing-key</c> command gives a usable pair to a program, and nothing to a person's screen.</summary>
public class NewSigningKeyCommandTests
{
    private static (int ExitCode, string Output, string Error) Run(bool outputIsVisible)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        int exitCode = NewSigningKeyCommand.Run(output, error, outputIsVisible);
        return (exitCode, output.ToString(), error.ToString());
    }

    [Test]
    public void IntoAnotherProgram_PrintsOneLineWithAMatchingPair()
    {
        (int exitCode, string output, string error) = Run(outputIsVisible: false);

        Dictionary<string, string> settings = JsonSerializer.Deserialize<Dictionary<string, string>>(output)!;
        using RSA privateKey = RSA.Create();
        privateKey.ImportPkcs8PrivateKey(Convert.FromBase64String(settings["Auth:SigningKey"]), out _);
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(error, Is.Empty);
            Assert.That(output.TrimEnd().Split('\n'), Has.Length.EqualTo(1));
            Assert.That(settings.Keys, Is.EquivalentTo(new[] { "Auth:SigningKey", "HubToken:PublicKeys:0" }));
            Assert.That(privateKey.KeySize, Is.EqualTo(2048));
            Assert.That(
                settings["HubToken:PublicKeys:0"],
                Is.EqualTo(Convert.ToBase64String(privateKey.ExportSubjectPublicKeyInfo())));
        });
    }

    [Test]
    public void EachRun_MakesAnotherPair()
    {
        string first = Run(outputIsVisible: false).Output;
        string second = Run(outputIsVisible: false).Output;

        Assert.That(second, Is.Not.EqualTo(first));
    }

    [Test]
    public void OnAScreen_RefusesAndPointsToTheScript()
    {
        (int exitCode, string output, string error) = Run(outputIsVisible: true);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain("New-SigningKey.ps1"));
        });
    }
}
