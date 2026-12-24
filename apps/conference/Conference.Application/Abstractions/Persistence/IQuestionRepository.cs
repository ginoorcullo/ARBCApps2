using Conference.Domain.Questions;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>
/// Loads and adds questions for commands. Loaded questions are tracked, so changes are saved by
/// <see cref="IUnitOfWork"/>.
/// </summary>
public interface IQuestionRepository
{
    /// <summary>Finds a question by id, with its queue entries.</summary>
    /// <param name="id">The question id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The question, or <see langword="null"/>.</returns>
    Task<QuestionPool?> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// Loads the In Queue questions with their queue entries, ordered by position. This is the <c>queued</c> list the
    /// <see cref="QueueState"/> rules take.
    /// </summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The queued questions, position 1 first.</returns>
    Task<IReadOnlyList<QuestionPool>> GetQueuedAsync(CancellationToken cancellationToken);

    /// <summary>Adds a new question; saved by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    /// <param name="question">The question.</param>
    void Add(QuestionPool question);
}
