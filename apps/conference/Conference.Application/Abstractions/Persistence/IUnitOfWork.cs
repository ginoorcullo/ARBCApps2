using Conference.Domain.Common;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>
/// Saves every change made through the repositories in one transaction.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves all pending changes. Expected database failures come back as a failed <see cref="Result"/>: a duplicate
    /// email or username, or a refresh token, question or the queue changed by another request at the same moment.
    /// </summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>
    /// Success, or <c>Auth.EmailInUse</c>, <c>Auth.UsernameTaken</c>, <c>Auth.InvalidRefreshToken</c>,
    /// <c>Question.ChangedByOthers</c> or <c>Queue.Changed</c>.
    /// </returns>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken);
}
