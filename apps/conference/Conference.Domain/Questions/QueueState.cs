using Conference.Domain.Common;
using Conference.Domain.References;

namespace Conference.Domain.Questions;

/// <summary>
/// The single row that versions the answering queue and holds the display switch (research R3, R5).
/// Every change to the queue goes through this class and raises <see cref="Version"/>, so two hosts can never
/// build on a stale queue: the row's concurrency token makes the second save fail.
/// </summary>
public sealed class QueueState : AuditableEntity
{
    /// <summary>The id of the only row.</summary>
    public const int SingletonId = 1;

    // For EF Core, which loads rows through this constructor.
    private QueueState()
    {
    }

    /// <summary>Always <see cref="SingletonId"/>.</summary>
    public int Id { get; private set; }

    /// <summary>Goes up by one on every change to the queue (queue, leave, reorder). Starts at 0.</summary>
    public int Version { get; private set; }

    /// <summary>Whether the display shows the question at position 1 (FR-021). Starts off.</summary>
    public bool IsDisplayLive { get; private set; }

    /// <summary>
    /// The starting state: <see cref="SingletonId"/>, version 0, display off. The database row is seeded with these
    /// same values, so production code never needs this; tests and fakes use it.
    /// </summary>
    /// <returns>A new state.</returns>
    public static QueueState CreateInitial() => new() { Id = SingletonId };

    /// <summary>Puts a Waiting question at the end of the queue (FR-009, FR-010).</summary>
    /// <param name="question">The question to queue.</param>
    /// <param name="queued">The In Queue questions, ordered by position.</param>
    /// <param name="maxActive">The active-entry limit (<c>Queue:MaxActiveEntries</c>).</param>
    /// <returns>Success, or <see cref="QuestionErrors.NotWaiting"/>, <see cref="QuestionErrors.QueueFull"/>.</returns>
    public Result Enqueue(QuestionPool question, IReadOnlyList<QuestionPool> queued, int maxActive)
    {
        Result result = question.Enqueue(queued.Count + 1, queued.Count, maxActive);
        if (result.IsSuccess)
        {
            Version++;
        }

        return result;
    }

    /// <summary>
    /// Rejects a queued question and moves the questions behind it up (FR-013, FR-014). A Waiting question doesn't
    /// touch the queue, so it is rejected with <see cref="QuestionPool.Reject"/> directly, not through here.
    /// </summary>
    /// <param name="question">The In Queue question to reject.</param>
    /// <param name="queued">The In Queue questions, ordered by position (including <paramref name="question"/>).</param>
    /// <returns>Success, or <see cref="QuestionErrors.NotInQueue"/> when the question isn't In Queue.</returns>
    public Result Reject(QuestionPool question, IReadOnlyList<QuestionPool> queued) =>
        RemoveFromQueue(question, queued, question.Reject);

    /// <summary>Marks a queued question answered and moves the questions behind it up (FR-011, FR-014).</summary>
    /// <param name="question">The In Queue question.</param>
    /// <param name="queued">The In Queue questions, ordered by position (including <paramref name="question"/>).</param>
    /// <returns>Success, or <see cref="QuestionErrors.NotInQueue"/>.</returns>
    public Result MarkDone(QuestionPool question, IReadOnlyList<QuestionPool> queued) =>
        RemoveFromQueue(question, queued, question.MarkDone);

    /// <summary>Sends a queued question back to Waiting and moves the questions behind it up (FR-012, FR-014).</summary>
    /// <param name="question">The In Queue question.</param>
    /// <param name="queued">The In Queue questions, ordered by position (including <paramref name="question"/>).</param>
    /// <returns>Success, or <see cref="QuestionErrors.NotInQueue"/>.</returns>
    public Result SendBack(QuestionPool question, IReadOnlyList<QuestionPool> queued) =>
        RemoveFromQueue(question, queued, question.SendBack);

    /// <summary>
    /// Applies a full new queue order, all or nothing (FR-018, FR-019). Checked in this order, so a host working from
    /// an old list always hears "reload" first:
    /// <list type="number">
    /// <item><paramref name="expectedVersion"/> must equal <see cref="Version"/>, else <see cref="QuestionErrors.QueueChanged"/>;</item>
    /// <item>the ids must be exactly the queued questions, each once, else <see cref="QuestionErrors.InvalidOrder"/>;</item>
    /// <item>while live, the on-screen question must stay first, else <see cref="QuestionErrors.OnAirMustStayFirst"/>.</item>
    /// </list>
    /// The current order again succeeds and changes nothing, <see cref="Version"/> included.
    /// </summary>
    /// <param name="orderedIds">Every queued question id, in the new order.</param>
    /// <param name="expectedVersion">The <see cref="Version"/> the host's list was loaded at.</param>
    /// <param name="queued">The In Queue questions, ordered by position.</param>
    /// <returns>Success or the first rule broken.</returns>
    public Result Reorder(IReadOnlyList<int> orderedIds, int expectedVersion, IReadOnlyList<QuestionPool> queued)
    {
        if (expectedVersion != Version)
        {
            return Result.Failure(QuestionErrors.QueueChanged);
        }

        Dictionary<int, QuestionPool> byId = queued.ToDictionary(question => question.Id);
        bool sameSet = orderedIds.Count == queued.Count
            && orderedIds.Distinct().Count() == orderedIds.Count
            && orderedIds.All(byId.ContainsKey);
        if (!sameSet)
        {
            return Result.Failure(QuestionErrors.InvalidOrder);
        }

        if (IsDisplayLive && queued.Count > 0 && orderedIds[0] != queued[0].Id)
        {
            return Result.Failure(QuestionErrors.OnAirMustStayFirst);
        }

        if (orderedIds.SequenceEqual(queued.Select(question => question.Id)))
        {
            return Result.Success();
        }

        // Positions shift through temporary duplicates; the deferred database constraint checks only the end result.
        for (int index = 0; index < orderedIds.Count; index++)
        {
            ActiveEntry(byId[orderedIds[index]]).MoveTo(index + 1);
        }

        Version++;
        return Result.Success();
    }

    /// <summary>
    /// Turns the display on (FR-021). Already on → nothing changes. Doesn't change <see cref="Version"/>: a host's
    /// loaded order stays valid when someone turns the display on.
    /// </summary>
    public void GoLive() => IsDisplayLive = true;

    /// <summary>Turns the display off (FR-021). Already off → nothing changes. Doesn't change <see cref="Version"/>.</summary>
    public void GoOff() => IsDisplayLive = false;

    /// <summary>The question the display shows: position 1 while live, otherwise none (FR-023).</summary>
    /// <param name="queued">The In Queue questions, ordered by position.</param>
    /// <returns>The question on screen, or <see langword="null"/> when the display is off or the queue is empty.</returns>
    public QuestionPool? Current(IReadOnlyList<QuestionPool> queued) => IsDisplayLive && queued.Count > 0 ? queued[0] : null;

    // Runs the question's own state change; on success closes the gap and versions the queue. Only In Queue
    // questions get here, so the queue never changes for a question that wasn't in it.
    private Result RemoveFromQueue(QuestionPool question, IReadOnlyList<QuestionPool> queued, Func<Result> change)
    {
        if (question.QuestionStatusId != QuestionStatusId.InQueue)
        {
            return Result.Failure(QuestionErrors.NotInQueue);
        }

        Result result = change();
        if (result.IsFailure)
        {
            return result;
        }

        CloseGap(queued, question);
        Version++;
        return result;
    }

    // Every question behind the one that left moves up one, keeping their order (FR-014). Questions in front keep
    // the same number, so nothing changes for them.
    private static void CloseGap(IReadOnlyList<QuestionPool> queued, QuestionPool removed)
    {
        int position = 1;
        foreach (QuestionPool question in queued.Where(q => !ReferenceEquals(q, removed)))
        {
            ActiveEntry(question).MoveTo(position++);
        }
    }

    private static QuestionQueue ActiveEntry(QuestionPool question) =>
        question.QueueEntries.SingleOrDefault(entry => entry.IsActive)
        ?? throw new InvalidOperationException($"Question {question.Id} is In Queue but has no active queue entry.");
}
