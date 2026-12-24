using Conference.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Conference.Api.Authentication;

/// <summary>
/// Checks the <c>Auth</c> settings when the app starts (research R10). Messages name the setting and never show
/// its value, because the signing key is a secret.
/// </summary>
public sealed class AuthOptionsValidator : IValidateOptions<AuthOptions>
{
    /// <summary>The smallest signing key, in bytes, for HMAC-SHA256.</summary>
    public const int MinSigningKeyBytes = 32;

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.SigningKey))
        {
            failures.Add("Auth:SigningKey is not set. Set it with dotnet user-secrets (local) or the Auth__SigningKey environment variable (hosted).");
        }
        else if (DecodedLength(options.SigningKey) is not int length || length < MinSigningKeyBytes)
        {
            failures.Add($"Auth:SigningKey must be Base64 text that decodes to at least {MinSigningKeyBytes} bytes.");
        }

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add("Auth:Issuer must not be blank.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add("Auth:Audience must not be blank.");
        }

        CheckRange(failures, "Auth:AccessTokenMinutes", options.AccessTokenMinutes, 1, 60);
        CheckRange(failures, "Auth:SessionDays", options.SessionDays, 1, 30);
        CheckRange(failures, "Auth:ResetCodeMinutes", options.ResetCodeMinutes, 5, 120);
        CheckRange(failures, "Auth:MaxFailedSignIns", options.MaxFailedSignIns, 1, 20);
        CheckRange(failures, "Auth:LockoutMinutes", options.LockoutMinutes, 1, 1440);
        CheckRange(failures, "Auth:MaxResetCodesPerHour", options.MaxResetCodesPerHour, 1, 10);

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static int? DecodedLength(string base64)
    {
        try
        {
            return Convert.FromBase64String(base64).Length;
        }
        catch (FormatException)
        {
            return null;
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
