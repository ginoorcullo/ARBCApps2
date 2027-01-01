using Identity.Domain.Accounts;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>
/// Loads and adds refresh tokens for commands. Changes are saved by <see cref="IUnitOfWork"/>.
/// </summary>
public interface IRefreshTokenRepository
{
    /// <summary>Finds the token whose stored hash is <paramref name="tokenHash"/>.</summary>
    /// <param name="tokenHash">The SHA-256 hash of the token the client sent.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The token, or <see langword="null"/>.</returns>
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>The session's tokens that are not revoked yet (used ones included), so they can all be revoked.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The tokens; empty when the session has already ended.</returns>
    Task<IReadOnlyList<RefreshToken>> GetActiveBySessionAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>The user's tokens that can still be exchanged (neither used nor revoked), across all sessions.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The tokens; at most one per live session.</returns>
    Task<IReadOnlyList<RefreshToken>> GetActiveByUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes every token, of any user, whose session has ended. A used token that hasn't expired stays, because using
    /// it again must still end its session.
    /// </summary>
    /// <remarks>
    /// Runs at once, without <see cref="IUnitOfWork"/>, and never throws: this is housekeeping, so a failure is only
    /// logged and must not spoil the sign-in that started it.
    /// </remarks>
    /// <param name="now">The current time.</param>
    /// <param name="cancellationToken">Cancels the clean-up.</param>
    /// <returns>A task that ends when the clean-up has run or failed.</returns>
    Task RemoveExpiredAsync(DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Adds a new token; saved by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    /// <param name="token">The token.</param>
    void Add(RefreshToken token);
}
