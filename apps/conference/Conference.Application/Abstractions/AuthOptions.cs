namespace Conference.Application.Abstractions;

/// <summary>
/// Sign-in and session settings, bound from the <c>Auth</c> configuration section and checked when the app starts.
/// Registered as a plain singleton value, so handlers don't need the Options package.
/// </summary>
public sealed class AuthOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Auth";

    /// <summary>Base64 HMAC key for signing access tokens; at least 32 bytes once decoded. A secret: never commit it.</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>The access token issuer (<c>iss</c>).</summary>
    public string Issuer { get; set; } = "conference-askus-api";

    /// <summary>The access token audience (<c>aud</c>).</summary>
    public string Audience { get; set; } = "conference-askus-ui";

    /// <summary>How long an access token is valid, in minutes (FR-008).</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>How long a session lasts from sign-in, in days; refreshing never extends it (FR-014).</summary>
    public int SessionDays { get; set; } = 7;

    /// <summary>How long a password reset code is valid, in minutes (FR-023).</summary>
    public int ResetCodeMinutes { get; set; } = 30;

    /// <summary>Consecutive failed sign-ins that lock the account (FR-011).</summary>
    public int MaxFailedSignIns { get; set; } = 5;

    /// <summary>How long a locked account stays locked, in minutes (FR-011).</summary>
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>The most reset codes delivered per account per hour (FR-024).</summary>
    public int MaxResetCodesPerHour { get; set; } = 3;
}
