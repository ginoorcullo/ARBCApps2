using Conference.Domain.Common;

namespace Conference.Domain.Questions;

/// <summary>
/// One entry putting a question in the answering queue. A question can have many entries over time (history),
/// but at most one active. Created and changed only through <see cref="QuestionPool"/>.
/// </summary>
public sealed class QuestionQueue : AuditableEntity
{
    internal QuestionQueue(int priority)
    {
        Priority = priority;
        IsActive = true;
    }

    // For EF Core, which loads rows through this constructor.
    private QuestionQueue()
    {
    }

    /// <summary>The database-generated id.</summary>
    public int Id { get; private set; }

    /// <summary>The queued question's id.</summary>
    public int QuestionPoolId { get; private set; }

    /// <summary>Lower is answered sooner. Set while active; <see langword="null"/> once inactive (FR-016).</summary>
    public int? Priority { get; private set; }

    /// <summary>Whether this entry is in the live queue. New entries are active (FR-015).</summary>
    public bool IsActive { get; private set; }

    // Called by QueueState when positions shift (closing a gap, or a saved order).
    internal void MoveTo(int priority)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Only an active queue entry can be moved.");
        }

        Priority = priority;
    }

    internal void Deactivate()
    {
        IsActive = false;
        Priority = null;
    }
}
