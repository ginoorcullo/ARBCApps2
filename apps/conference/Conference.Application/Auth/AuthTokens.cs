namespace Conference.Application.Auth;

/// <summary>The tokens returned by sign-in and refresh.</summary>
/// <param name="AccessToken">The short-lived access token.</param>
/// <param name="AccessTokenExpiresAt">When the access token expires.</param>
/// <param name="RefreshToken">The plain refresh token; only its hash is stored.</param>
/// <param name="RefreshTokenExpiresAt">The session's absolute end; doesn't move on refresh.</param>
public sealed record AuthTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);
