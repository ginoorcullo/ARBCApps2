using System.Security.Cryptography;
using Microsoft.Extensions.Options;

namespace Shared.Api;

/// <summary>
/// Checks the <c>HubToken</c> settings when the app starts. Messages name the setting and never show its value: a public
/// key isn't secret, but someone may have put the private key there by mistake.
/// </summary>
public sealed class HubTokenOptionsValidator : IValidateOptions<HubTokenOptions>
{
    /// <summary>The smallest RSA key, in bits, that is still considered safe.</summary>
    public const int MinKeyBits = 2048;

    private const string IssuerKey = "HubToken:Issuer";
    private const string PublicKeysKey = "HubToken:PublicKeys";

    /// <summary>Checks the issuer, every public key, and the list as a whole.</summary>
    /// <param name="name">The options instance name (unused; there is one instance).</param>
    /// <param name="options">The bound settings.</param>
    /// <returns>Success, or one failure message per problem.</returns>
    public ValidateOptionsResult Validate(string? name, HubTokenOptions options)
    {
        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add($"{IssuerKey} must not be blank.");
        }

        if (options.PublicKeys.Length == 0)
        {
            failures.Add($"{PublicKeysKey} must contain at least one key. Set HubToken__PublicKeys__0 on the host.");
        }

        for (int index = 0; index < options.PublicKeys.Length; index++)
        {
            if (KeyProblem(options.PublicKeys[index]) is string problem)
            {
                failures.Add($"{PublicKeysKey}:{index} {problem}");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>What is wrong with one entry, or null. The entry itself is null when a JSON file says so.</summary>
    private static string? KeyProblem(string? entry)
    {
        const string notAPublicKey = "must be an RSA public key: Base64 of its SubjectPublicKeyInfo form, on one line.";

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(entry ?? "");
        }
        catch (FormatException)
        {
            return notAPublicKey;
        }

        using RSA rsa = RSA.Create();
        if (CanRead(rsa.ImportPkcs8PrivateKey, bytes) || CanRead(rsa.ImportRSAPrivateKey, bytes))
        {
            return "is a private key, which only identity may have. Set the public key here, and make a new key pair.";
        }

        if (!CanRead(rsa.ImportSubjectPublicKeyInfo, bytes))
        {
            return notAPublicKey;
        }

        return rsa.KeySize < MinKeyBits ? $"must have at least {MinKeyBits} bits." : null;
    }

    /// <summary>One of RSA's import methods.</summary>
    private delegate void ImportKey(ReadOnlySpan<byte> source, out int bytesRead);

    /// <summary>Whether the bytes are a key in the form that <paramref name="import"/> reads, with nothing after it.</summary>
    private static bool CanRead(ImportKey import, byte[] bytes)
    {
        try
        {
            import(bytes, out int bytesRead);
            return bytesRead == bytes.Length;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
