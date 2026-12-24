using Conference.Application.Abstractions;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>One set of connected fakes, so each question handler test builds its handler from the same parts.</summary>
public sealed class QuestionTestContext
{
    /// <summary>The unit of work.</summary>
    public FakeUnitOfWork UnitOfWork { get; } = new();

    /// <summary>The current user (nobody, until a test signs someone in).</summary>
    public FakeCurrentUser CurrentUser { get; } = new();

    /// <summary>The queue settings (limit 10, the default).</summary>
    public QueueOptions QueueOptions { get; } = new();

    /// <summary>The questions.</summary>
    public FakeQuestionRepository Questions { get; } = new();

    /// <summary>The queue state.</summary>
    public FakeQueueStateRepository States { get; } = new();

    /// <summary>The read-only projections.</summary>
    public FakeQuestionQueries Queries { get; } = new();

    /// <summary>Records the changes handlers announce to open screens (feature 014).</summary>
    public FakeQuestionsChangedNotifier Notifier { get; } = new();

    /// <summary>Adds a Waiting question (id assigned by <see cref="Questions"/>).</summary>
    /// <param name="text">The question text.</param>
    /// <returns>The question.</returns>
    public QuestionPool AddWaiting(string text = "Why?")
    {
        QuestionPool question = QuestionPool.Create(text, null).Value;
        Questions.Add(question);
        return question;
    }

    /// <summary>Adds a question and queues it at the end, through the queue state.</summary>
    /// <param name="text">The question text.</param>
    /// <returns>The question.</returns>
    public QuestionPool AddQueued(string text = "Queued?")
    {
        List<QuestionPool> queued = Queued();
        QuestionPool question = AddWaiting(text);
        States.State.Enqueue(question, queued, QueueOptions.MaxActiveEntries);
        return question;
    }

    /// <summary>The In Queue questions by position, as the repository would load them.</summary>
    /// <returns>The queued questions.</returns>
    public List<QuestionPool> Queued() =>
        Questions.Added
            .Where(q => q.QuestionStatusId == QuestionStatusId.InQueue)
            .OrderBy(q => q.QueueEntries.Single(e => e.IsActive).Priority)
            .ToList();
}
