using Conference.Domain.Questions;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>Loads the single queue-state row for commands; changes are saved by <see cref="IUnitOfWork"/>.</summary>
public interface IQueueStateRepository
{
    /// <summary>Loads the queue state (tracked).</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The queue state. It always exists: the migration seeds it.</returns>
    Task<QueueState> GetAsync(CancellationToken cancellationToken);
}
