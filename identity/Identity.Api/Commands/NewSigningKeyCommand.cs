using System.Security.Cryptography;
using System.Text.Json;

namespace Identity.Api.Commands;

/// <summary>
/// The <c>new-signing-key</c> command-line mode: makes a key pair for signing access tokens and prints it for another
/// program to read. Used by <c>identity/tools/New-SigningKey.ps1</c>, so the private key never appears on a screen.
/// </summary>
public static class NewSigningKeyCommand
{
    /// <summary>The command-line argument that selects this mode.</summary>
    public const string Argument = "new-signing-key";

    /// <summary>The size of a new key, in bits.</summary>
    public const int KeyBits = 2048;

    /// <summary>The setting that gets the private key.</summary>
    public const string PrivateKeySetting = "Auth:SigningKey";

    /// <summary>The setting that gets the public key.</summary>
    public const string PublicKeySetting = "HubToken:PublicKeys:0";

    /// <summary>Whether the app was started in this mode.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns><see langword="true"/> when <c>new-signing-key</c> is present.</returns>
    public static bool IsRequested(string[] args) => args.Contains(Argument, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Prints a new key pair as one line of JSON, named after the settings, so it can go straight into
    /// <c>dotnet user-secrets set</c>. Prints nothing secret when a person would see it.
    /// </summary>
    /// <param name="output">Where the key pair goes.</param>
    /// <param name="error">Where the refusal goes.</param>
    /// <param name="outputIsVisible">Whether <paramref name="output"/> is a terminal window.</param>
    /// <returns>The process exit code: 0 on success, 1 when refused.</returns>
    public static int Run(TextWriter output, TextWriter error, bool outputIsVisible)
    {
        if (outputIsVisible)
        {
            error.WriteLine($"{Argument} doesn't show a private key on the screen. Run identity/tools/New-SigningKey.ps1 instead.");
            return 1;
        }

        using RSA rsa = RSA.Create(KeyBits);
        Dictionary<string, string> settings = new()
        {
            [PrivateKeySetting] = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()),
            [PublicKeySetting] = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()),
        };
        output.WriteLine(JsonSerializer.Serialize(settings));
        return 0;
    }
}
