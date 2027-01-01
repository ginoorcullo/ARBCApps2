using Shared.Domain;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>
/// Saves every change made through the repositories in one transaction.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves all pending changes. Expected database failures come back as a failed <see cref="Result"/>: a duplicate
    /// email or username, or another request that used the same refresh token, took away a hub admin, or changed the same
    /// person's role at the same moment.
    /// </summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>
    /// Success, or <c>Auth.EmailInUse</c>, <c>Auth.UsernameTaken</c>, <c>Auth.InvalidRefreshToken</c> or
    /// <c>Accounts.ChangedByOthers</c>.
    /// </returns>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken);
}
