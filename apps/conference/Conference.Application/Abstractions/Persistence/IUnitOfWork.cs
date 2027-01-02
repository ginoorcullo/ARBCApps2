using Shared.Domain;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>
/// Saves every change made through the repositories in one transaction.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Saves all pending changes. Expected database failures come back as a failed <see cref="Result"/>: a
    /// question or the queue changed by another request at the same moment.
    /// </summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>
    /// Success, <c>Question.ChangedByOthers</c> or <c>Queue.Changed</c>.
    /// </returns>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken);
}
