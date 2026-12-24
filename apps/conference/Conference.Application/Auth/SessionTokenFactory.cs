using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Users;

namespace Conference.Application.Auth;

/// <summary>
/// Issues an access token plus a new refresh token for a session. Shared by sign-in and refresh, so both create
/// tokens the same way. The caller saves through <see cref="IUnitOfWork"/>.
/// </summary>
/// <param name="accessTokenIssuer">Creates the access token.</param>
/// <param name="secretGenerator">Creates the refresh token and its hash.</param>
/// <param name="refreshTokens">Where the new refresh token is added.</param>
public sealed class SessionTokenFactory(
    IAccessTokenIssuer accessTokenIssuer,
    ISecretGenerator secretGenerator,
    IRefreshTokenRepository refreshTokens)
{
    /// <summary>Creates the token pair and adds the refresh token (hash only) to the repository.</summary>
    /// <param name="user">The user.</param>
    /// <param name="sessionId">The session (new on sign-in, unchanged on refresh).</param>
    /// <param name="sessionExpiresAt">The session's absolute end (unchanged on refresh).</param>
    /// <returns>The tokens for the client and the id of the stored refresh token.</returns>
    public IssuedSession Create(User user, Guid sessionId, DateTimeOffset sessionExpiresAt)
    {
        AccessToken accessToken = accessTokenIssuer.Issue(user, sessionId);
        GeneratedSecret secret = secretGenerator.Create();

        RefreshToken refreshToken = RefreshToken.Issue(user.Id, sessionId, secret.Hash, sessionExpiresAt);
        refreshTokens.Add(refreshToken);

        AuthTokens tokens = new(accessToken.Value, accessToken.ExpiresAt, secret.Value, sessionExpiresAt);
        return new IssuedSession(tokens, refreshToken.Id);
    }
}

/// <summary>The result of <see cref="SessionTokenFactory.Create"/>.</summary>
/// <param name="Tokens">What the client receives.</param>
/// <param name="RefreshTokenId">The id of the new refresh-token row (a used token links to it).</param>
public sealed record IssuedSession(AuthTokens Tokens, Guid RefreshTokenId);
