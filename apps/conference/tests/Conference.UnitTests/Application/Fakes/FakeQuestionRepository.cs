using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Questions;
using Conference.Domain.References;

namespace Conference.UnitTests.Application.Fakes;

/// <summary>Questions in memory. <see cref="Add"/> hands out ids 1, 2, 3…, the way the database would on save.</summary>
public sealed class FakeQuestionRepository : IQuestionRepository
{
    private readonly List<QuestionPool> _questions = [];
    private int _nextId = 1;

    /// <summary>Every question added, in order.</summary>
    public IReadOnlyList<QuestionPool> Added => _questions;

    /// <summary>Whether <see cref="GetQueuedAsync"/> was called.</summary>
    public bool QueuedLoaded { get; private set; }

    /// <inheritdoc />
    public Task<QuestionPool?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        Task.FromResult(_questions.SingleOrDefault(q => q.Id == id));

    /// <inheritdoc />
    public Task<IReadOnlyList<QuestionPool>> GetQueuedAsync(CancellationToken cancellationToken)
    {
        QueuedLoaded = true;
        IReadOnlyList<QuestionPool> queued = _questions
            .Where(q => q.QuestionStatusId == QuestionStatusId.InQueue)
            .OrderBy(q => q.QueueEntries.Single(e => e.IsActive).Priority)
            .ToList();
        return Task.FromResult(queued);
    }

    /// <inheritdoc />
    public void Add(QuestionPool question) => _questions.Add(TestIds.Assign(question, _nextId++));
}
