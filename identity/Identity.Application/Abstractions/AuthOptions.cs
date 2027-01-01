namespace Identity.Application.Abstractions;

/// <summary>
/// Sign-in and session settings, bound from the <c>Auth</c> configuration section and checked when the app starts.
/// Registered as a plain singleton value, so handlers don't need the Options package.
/// </summary>
public sealed class AuthOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Auth";

    /// <summary>
    /// The RSA private key that signs access tokens: Base64 of its PKCS#8 form, at least 2048 bits. Only identity has it.
    /// A secret: never commit it. The command <c>new-signing-key</c> makes one.
    /// </summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>
    /// The access token issuer (<c>iss</c>). Filled from <c>HubToken:Issuer</c>, the setting that every API checks tokens
    /// against, so identity can't sign with one name and check for another.
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>How long an access token is valid, in minutes. A changed role reaches the apps within this time.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>How long a session lasts from sign-in, in days; refreshing never extends it.</summary>
    public int SessionDays { get; set; } = 7;

    /// <summary>How long a password reset code is valid, in minutes.</summary>
    public int ResetCodeMinutes { get; set; } = 30;

    /// <summary>Consecutive failed sign-ins that lock the account.</summary>
    public int MaxFailedSignIns { get; set; } = 5;

    /// <summary>How long a locked account stays locked, in minutes.</summary>
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>The most reset codes a person can request for their account per hour. Codes by a hub admin don't count.</summary>
    public int MaxResetCodesPerHour { get; set; } = 3;
}
