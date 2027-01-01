using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>
/// One issued refresh token, which renews a session once. Every token from one sign-in shares a <see cref="SessionId"/>
/// and the same absolute <see cref="ExpiresAt"/> (session end). Only a hash of the token is stored.
/// </summary>
public sealed class RefreshToken : AuditableEntity
{
    private RefreshToken(Guid id, Guid userId, Guid sessionId, string tokenHash, DateTimeOffset expiresAt)
    {
        Id = id;
        UserId = userId;
        SessionId = sessionId;
        TokenHash = tokenHash;
        ExpiresAt = expiresAt;
    }

    // For EF Core, which loads rows through this constructor.
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    /// <summary>A time-ordered (version 7) GUID.</summary>
    public Guid Id { get; private set; }

    /// <summary>The user the token belongs to.</summary>
    public Guid UserId { get; private set; }

    /// <summary>The sign-in this token descends from; carried in the access token as <c>sid</c>.</summary>
    public Guid SessionId { get; private set; }

    /// <summary>The SHA-256 hash (64 lowercase hex characters) of the token. Never the token itself.</summary>
    public string TokenHash { get; private set; }

    /// <summary>The session's absolute end: sign-in time plus the session length. Copied unchanged on rotation.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>When the token was exchanged for a new one.</summary>
    public DateTimeOffset? UsedAt { get; private set; }

    /// <summary>When the token was revoked (logout, reuse detection, password change or reset).</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>The token issued in exchange for this one; for tracing only.</summary>
    public Guid? ReplacedByTokenId { get; private set; }

    /// <summary>Creates a new, usable token.</summary>
    /// <param name="userId">The owner.</param>
    /// <param name="sessionId">The sign-in it belongs to.</param>
    /// <param name="tokenHash">The hash of the plain token.</param>
    /// <param name="expiresAt">The session's absolute end.</param>
    /// <returns>The token.</returns>
    public static RefreshToken Issue(Guid userId, Guid sessionId, string tokenHash, DateTimeOffset expiresAt) =>
        new(Guid.CreateVersion7(), userId, sessionId, tokenHash, expiresAt);

    /// <summary>Whether the token can be exchanged at <paramref name="now"/>.</summary>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when it is unused, not revoked and the session hasn't ended.</returns>
    public bool IsUsable(DateTimeOffset now) => UsedAt is null && RevokedAt is null && now < ExpiresAt;

    /// <summary>
    /// Whether the token was already exchanged. Presenting such a token again means it was copied, so the whole session
    /// is ended. That is why used tokens are kept until they expire.
    /// </summary>
    public bool WasUsed => UsedAt is not null;

    /// <summary>Exchanges the token for <paramref name="replacementId"/>. A token can be used once.</summary>
    /// <param name="now">The current time.</param>
    /// <param name="replacementId">The id of the token issued in exchange.</param>
    /// <returns>Success, or <see cref="AuthErrors.InvalidRefreshToken"/> when the token is not usable.</returns>
    public Result Use(DateTimeOffset now, Guid replacementId)
    {
        if (!IsUsable(now))
        {
            return Result.Failure(AuthErrors.InvalidRefreshToken);
        }

        UsedAt = now;
        ReplacedByTokenId = replacementId;
        return Result.Success();
    }

    /// <summary>Revokes the token. Calling it again keeps the first revocation time.</summary>
    /// <param name="now">The current time.</param>
    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
