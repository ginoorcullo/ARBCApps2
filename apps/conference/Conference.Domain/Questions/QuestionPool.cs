using Conference.Domain.Common;
using Conference.Domain.References;

namespace Conference.Domain.Questions;

/// <summary>
/// One submitted question in the pool.
/// </summary>
public sealed class QuestionPool : AuditableEntity
{
    /// <summary>The maximum length of the question text.</summary>
    public const int MaxQuestionLength = 2000;

    /// <summary>The maximum length of the asker name.</summary>
    public const int MaxAskedByLength = 50;

    private readonly List<QuestionQueue> _queueEntries = [];

    private QuestionPool(string question, string? askedBy, QuestionDetails otherDetails)
    {
        Question = question;
        AskedBy = askedBy;
        OtherDetails = otherDetails;
        QuestionStatusId = QuestionStatusId.Waiting;
    }

    // For EF Core, which loads rows through this constructor and then sets every mapped property, OtherDetails included.
    private QuestionPool()
    {
        Question = string.Empty;
        OtherDetails = QuestionDetails.None;
    }

    /// <summary>The database-generated id.</summary>
    public int Id { get; private set; }

    /// <summary>The question text: not blank, at most 2,000 characters.</summary>
    public string Question { get; private set; }

    /// <summary>Who asked, as free text, or <see langword="null"/> for an anonymous question.</summary>
    public string? AskedBy { get; private set; }

    /// <summary>
    /// Optional details (<c>OtherDetails</c>, feature 013), never null. Set only by <see cref="Create"/>: the status
    /// actions never change it, so details a later version adds are kept (research R2).
    /// </summary>
    public QuestionDetails OtherDetails { get; private set; }

    /// <summary>The current status.</summary>
    public QuestionStatusId QuestionStatusId { get; private set; }

    /// <summary>Every queue entry for this question, active or not.</summary>
    public IReadOnlyCollection<QuestionQueue> QueueEntries => _queueEntries;

    /// <summary>
    /// Puts a Waiting question in the queue.
    /// </summary>
    /// <param name="priority">Lower is answered sooner; at least 1. Uniqueness among active entries is enforced by the database.</param>
    /// <param name="activeCount">How many queue entries are active right now.</param>
    /// <param name="maxActive">The active-entry limit (<c>Queue:MaxActiveEntries</c>).</param>
    /// <returns>Success, or <see cref="QuestionErrors.NotWaiting"/>, <see cref="QuestionErrors.InvalidPriority"/>, <see cref="QuestionErrors.QueueFull"/>.</returns>
    public Result Enqueue(int priority, int activeCount, int maxActive)
    {
        if (QuestionStatusId != QuestionStatusId.Waiting)
        {
            return Result.Failure(QuestionErrors.NotWaiting);
        }

        if (priority < 1)
        {
            return Result.Failure(QuestionErrors.InvalidPriority);
        }

        if (activeCount >= maxActive)
        {
            return Result.Failure(QuestionErrors.QueueFull);
        }

        _queueEntries.Add(new QuestionQueue(priority));
        QuestionStatusId = QuestionStatusId.InQueue;
        return Result.Success();
    }

    /// <summary>Marks a queued question as answered and takes it out of the active queue (FR-019).</summary>
    /// <returns>Success, or <see cref="QuestionErrors.NotInQueue"/>.</returns>
    public Result MarkDone()
    {
        if (QuestionStatusId != QuestionStatusId.InQueue)
        {
            return Result.Failure(QuestionErrors.NotInQueue);
        }

        DeactivateActiveEntry();
        QuestionStatusId = QuestionStatusId.Done;
        return Result.Success();
    }

    /// <summary>
    /// Sends a queued question back to Waiting, to be answered later (feature 005, FR-012). Its queue entry becomes
    /// inactive and is kept as history; the question can be queued again.
    /// </summary>
    /// <returns>Success, or <see cref="QuestionErrors.NotInQueue"/>.</returns>
    public Result SendBack()
    {
        if (QuestionStatusId != QuestionStatusId.InQueue)
        {
            return Result.Failure(QuestionErrors.NotInQueue);
        }

        DeactivateActiveEntry();
        QuestionStatusId = QuestionStatusId.Waiting;
        return Result.Success();
    }

    /// <summary>Rejects a Waiting or queued question, taking it out of the active queue if needed (FR-019).</summary>
    /// <returns>Success, or <see cref="QuestionErrors.AlreadyClosed"/>.</returns>
    public Result Reject()
    {
        if (QuestionStatusId is QuestionStatusId.Done or QuestionStatusId.Rejected)
        {
            return Result.Failure(QuestionErrors.AlreadyClosed);
        }

        DeactivateActiveEntry();
        QuestionStatusId = QuestionStatusId.Rejected;
        return Result.Success();
    }

    private void DeactivateActiveEntry()
    {
        foreach (QuestionQueue entry in _queueEntries.Where(e => e.IsActive))
        {
            entry.Deactivate();
        }
    }

    /// <summary>Creates a new question in the Waiting status (FR-012).</summary>
    /// <param name="question">The text; trimmed, required, at most 2,000 characters.</param>
    /// <param name="askedBy">The asker's name; trimmed, at most 50 characters. Blank means anonymous.</param>
    /// <param name="church">
    /// The guest's church (feature 013); trimmed, at most 60 characters. Blank means none. Optional so existing callers
    /// stay as they are.
    /// </param>
    /// <returns>The new question, or the first validation error (text, then name, then church).</returns>
    public static Result<QuestionPool> Create(string question, string? askedBy, string? church = null)
    {
        question = question.Trim();
        askedBy = string.IsNullOrWhiteSpace(askedBy) ? null : askedBy.Trim();
        church = string.IsNullOrWhiteSpace(church) ? null : church.Trim();

        if (question.Length == 0)
        {
            return Result.Failure<QuestionPool>(QuestionErrors.TextRequired);
        }

        if (question.Length > MaxQuestionLength)
        {
            return Result.Failure<QuestionPool>(QuestionErrors.TextTooLong);
        }

        if (askedBy is { Length: > MaxAskedByLength })
        {
            return Result.Failure<QuestionPool>(QuestionErrors.AskedByTooLong);
        }

        if (church is { Length: > QuestionDetails.MaxChurchLength })
        {
            return Result.Failure<QuestionPool>(QuestionErrors.ChurchTooLong);
        }

        return Result.Success(new QuestionPool(question, askedBy, new QuestionDetails(church)));
    }
}
