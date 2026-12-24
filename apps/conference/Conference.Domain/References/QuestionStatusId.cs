namespace Conference.Domain.References;

/// <summary>
/// Question statuses. Values match the fixed ids in the <c>reference.QuestionStatus</c> table.
/// </summary>
public enum QuestionStatusId
{
    /// <summary>Submitted, not yet queued.</summary>
    Waiting = 1,

    /// <summary>In the answering queue.</summary>
    InQueue = 2,

    /// <summary>Answered. Final.</summary>
    Done = 3,

    /// <summary>Won't be answered. Final.</summary>
    Rejected = 4,
}
