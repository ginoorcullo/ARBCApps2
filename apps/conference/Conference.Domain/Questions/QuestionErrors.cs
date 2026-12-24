using Conference.Domain.Common;

namespace Conference.Domain.Questions;

/// <summary>
/// Expected failures when submitting, moving or ordering questions. A status that doesn't allow the action is a
/// <see cref="ErrorType.Conflict"/> (the request was well formed, but the data has moved on), so a client can tell
/// "fix your input" apart from "reload".
/// </summary>
public static class QuestionErrors
{
    /// <summary>The question text is blank.</summary>
    public static readonly Error TextRequired = new("Question.TextRequired", "Question text is required.");

    /// <summary>The question text is too long.</summary>
    public static readonly Error TextTooLong = new("Question.TextTooLong", $"Question text must be at most {QuestionPool.MaxQuestionLength} characters.");

    /// <summary>The asker name is too long.</summary>
    public static readonly Error AskedByTooLong = new("Question.AskedByTooLong", $"Asker name must be at most {QuestionPool.MaxAskedByLength} characters.");

    /// <summary>The church is too long (feature 013).</summary>
    public static readonly Error ChurchTooLong = new("Question.ChurchTooLong", $"Church must be at most {QuestionDetails.MaxChurchLength} characters.");

    /// <summary>Too many questions from one guest or one network in a short time (feature 007, research R7).</summary>
    public static readonly Error TooManySubmissions = new("Question.TooManySubmissions", "Too many questions sent in a short time. Try again shortly.", ErrorType.TooManyRequests);

    /// <summary>Only a Waiting question can be queued.</summary>
    public static readonly Error NotWaiting = new("Question.NotWaiting", "Only a waiting question can be queued.", ErrorType.Conflict);

    /// <summary>Only a queued question can be marked done or sent back.</summary>
    public static readonly Error NotInQueue = new("Question.NotInQueue", "Only a queued question can be marked done or sent back.", ErrorType.Conflict);

    /// <summary>The question is already Done or Rejected.</summary>
    public static readonly Error AlreadyClosed = new("Question.AlreadyClosed", "The question is already done or rejected.", ErrorType.Conflict);

    /// <summary>Priority must be 1 or more. An internal guard: the API never takes a priority.</summary>
    public static readonly Error InvalidPriority = new("Queue.InvalidPriority", "Priority must be a whole number of at least 1.");

    /// <summary>
    /// The caller may sift the pool but not change the queue, for example a Co-Host rejecting a queued question
    /// (feature 015, research R4).
    /// </summary>
    public static readonly Error QueueChangeNotAllowed = new("Queue.ChangeNotAllowed", "Only a Host or Admin can change the queue.", ErrorType.Forbidden);

    /// <summary>The active queue has reached its limit.</summary>
    public static readonly Error QueueFull = new("Queue.Full", "The queue is full.", ErrorType.Conflict);

    /// <summary>No question has the given id.</summary>
    public static readonly Error NotFound = new("Question.NotFound", "The question doesn't exist.", ErrorType.NotFound);

    /// <summary>Another request changed the same question first (research R4).</summary>
    public static readonly Error ChangedByOthers = new("Question.ChangedByOthers", "The question was changed by someone else. Reload and try again.", ErrorType.Conflict);

    /// <summary>The status filter isn't one of the status names.</summary>
    public static readonly Error InvalidStatus = new("Question.InvalidStatus", "Status must be Waiting, InQueue, Done or Rejected.");

    /// <summary>The queue changed since the caller loaded it, or another request changed it first (research R3).</summary>
    public static readonly Error QueueChanged = new("Queue.Changed", "The queue has changed. Reload and try again.", ErrorType.Conflict);

    /// <summary>A saved order doesn't list exactly the queued questions, each once.</summary>
    public static readonly Error InvalidOrder = new("Queue.InvalidOrder", "The order must list every queued question exactly once.");

    /// <summary>While the display is live, a saved order must keep the on-screen question first.</summary>
    public static readonly Error OnAirMustStayFirst = new("Queue.OnAirMustStayFirst", "The question on screen must stay first while the display is live.", ErrorType.Conflict);
}
