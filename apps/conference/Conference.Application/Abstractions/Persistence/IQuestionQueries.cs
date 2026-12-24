using Conference.Application.Display;
using Conference.Application.Questions;
using Conference.Domain.References;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>Read-only question queries, projected straight to DTOs.</summary>
public interface IQuestionQueries
{
    /// <summary>
    /// Lists questions: In Queue by position, then Waiting by submission time (oldest first), then Done by
    /// submission time, ties broken by id (FR-005 to FR-007).
    /// </summary>
    /// <param name="status">Only this status; <see langword="null"/> means Waiting, In Queue and Done (not Rejected).</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The questions, in that order.</returns>
    Task<IReadOnlyList<QuestionDto>> ListAsync(QuestionStatusId? status, CancellationToken cancellationToken);

    /// <summary>Reads one question, in any status (FR-008).</summary>
    /// <param name="id">The question id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The question, or <see langword="null"/> when no question has the id.</returns>
    Task<QuestionDto?> GetByIdAsync(int id, CancellationToken cancellationToken);

    /// <summary>
    /// What the display shows: while the switch is live, the question at position 1 (text and asker only);
    /// otherwise, or with an empty queue, nothing (FR-023). Reads the latest saved state every time (FR-024).
    /// </summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The display content.</returns>
    Task<DisplayDto> GetDisplayAsync(CancellationToken cancellationToken);

    /// <summary>The display switch's position (FR-021).</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The position.</returns>
    Task<DisplaySwitchDto> GetSwitchAsync(CancellationToken cancellationToken);

    /// <summary>The queue with its version and the display switch, for reordering (US6).</summary>
    /// <param name="maxActive">The queue limit, passed through to the result.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The queue, position 1 first.</returns>
    Task<QueueDto> GetQueueAsync(int maxActive, CancellationToken cancellationToken);
}
