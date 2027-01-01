using System.Security.Cryptography;
using Identity.Application.Abstractions;
using Microsoft.Extensions.Options;
using Shared.Api;

namespace Identity.Api.Authentication;

/// <summary>
/// Checks the <c>Auth</c> settings when the app starts. Messages name the setting and never show its value, because the
/// signing key is a secret. The issuer and the public keys have their own check, <see cref="HubTokenOptionsValidator"/>.
/// </summary>
/// <param name="configuration">
/// The app configuration. The public keys are read from it directly: asking for the checked <see cref="HubTokenOptions"/>
/// would throw when one of them is bad, and hide what is wrong here.
/// </param>
public sealed class AuthOptionsValidator(IConfiguration configuration) : IValidateOptions<AuthOptions>
{
    private const string SigningKeySetting = "Auth:SigningKey";

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        List<string> failures = [];

        if (SigningKeyProblem(options.SigningKey) is string problem)
        {
            failures.Add($"{SigningKeySetting} {problem}");
        }

        CheckRange(failures, "Auth:AccessTokenMinutes", options.AccessTokenMinutes, 1, 60);
        CheckRange(failures, "Auth:SessionDays", options.SessionDays, 1, 30);
        CheckRange(failures, "Auth:ResetCodeMinutes", options.ResetCodeMinutes, 5, 120);
        CheckRange(failures, "Auth:MaxFailedSignIns", options.MaxFailedSignIns, 1, 20);
        CheckRange(failures, "Auth:LockoutMinutes", options.LockoutMinutes, 1, 1440);
        CheckRange(failures, "Auth:MaxResetCodesPerHour", options.MaxResetCodesPerHour, 1, 10);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private string? SigningKeyProblem(string signingKey)
    {
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            return "is not set. Set it with dotnet user-secrets (local) or the Auth__SigningKey environment variable (hosted).";
        }

        using RSA privateKey = RSA.Create();
        if (!CanRead(privateKey.ImportPkcs8PrivateKey, signingKey))
        {
            return "must be an RSA private key: Base64 of its PKCS#8 form, on one line.";
        }

        if (privateKey.KeySize < HubTokenOptionsValidator.MinKeyBits)
        {
            return $"must have at least {HubTokenOptionsValidator.MinKeyBits} bits.";
        }

        // Without its public half in the list, every API would refuse the tokens that identity signs with it.
        string[] publicKeys = configuration.GetSection(HubTokenOptions.SectionName).Get<HubTokenOptions>()?.PublicKeys ?? [];
        byte[] publicHalf = privateKey.ExportSubjectPublicKeyInfo();
        return publicKeys.Any(publicKey => IsSameKey(publicKey, publicHalf))
            ? null
            : "doesn't belong to any key in HubToken:PublicKeys. Set the public key of the same pair there.";
    }

    private static bool IsSameKey(string? publicKey, byte[] publicHalf)
    {
        // Exported again before comparing, so only the key itself counts and not how its text was written.
        using RSA rsa = RSA.Create();
        return CanRead(rsa.ImportSubjectPublicKeyInfo, publicKey) && rsa.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(publicHalf);
    }

    /// <summary>One of RSA's import methods.</summary>
    private delegate void ImportKey(ReadOnlySpan<byte> source, out int bytesRead);

    /// <summary>Whether the text is Base64 of a key in the form that <paramref name="import"/> reads, with nothing after it.</summary>
    private static bool CanRead(ImportKey import, string? base64)
    {
        try
        {
            byte[] bytes = Convert.FromBase64String(base64 ?? string.Empty);
            import(bytes, out int bytesRead);
            return bytesRead == bytes.Length;
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return false;
        }
    }

    private static void CheckRange(List<string> failures, string key, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            failures.Add($"{key} must be between {min} and {max}.");
        }
    }
}
