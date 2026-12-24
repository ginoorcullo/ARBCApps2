using Conference.Application.Auth;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body returned by login and refresh-token (contracts/auth-api.md).</summary>
/// <param name="TokenType">Always "Bearer".</param>
/// <param name="AccessToken">Send as <c>Authorization: Bearer &lt;accessToken&gt;</c>.</param>
/// <param name="AccessTokenExpiresAt">When the access token expires (15 minutes).</param>
/// <param name="RefreshToken">Exchange it at <c>/api/conference/auth/refresh-token</c>; it works once.</param>
/// <param name="RefreshTokenExpiresAt">The session's absolute end; doesn't move on refresh.</param>
public sealed record AuthTokensResponse(
    string TokenType,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="tokens">The issued tokens.</param>
    /// <returns>The response body.</returns>
    public static AuthTokensResponse From(AuthTokens tokens) => new(
        "Bearer", tokens.AccessToken, tokens.AccessTokenExpiresAt, tokens.RefreshToken, tokens.RefreshTokenExpiresAt);
}
