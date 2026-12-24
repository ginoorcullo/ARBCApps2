using Conference.Domain.Users;

namespace Conference.Application.Abstractions.Persistence;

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

    /// <summary>Adds a new token; saved by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    /// <param name="token">The token.</param>
    void Add(RefreshToken token);
}
