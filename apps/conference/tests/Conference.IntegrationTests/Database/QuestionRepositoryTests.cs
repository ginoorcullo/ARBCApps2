using Conference.Domain.Questions;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>The command-side loads: a question with its entries, the queue by position, the queue state.</summary>
public class QuestionRepositoryTests : DatabaseTestBase
{
    private async Task<int> SaveAsync(string text, Action<QuestionPool>? change = null)
    {
        QuestionPool question = QuestionPool.Create(text, null).Value;
        change?.Invoke(question);
        ConferenceDbContext context = NewContext();
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        return question.Id;
    }

    [Test]
    public async Task GetById_LoadsTheQueueEntries()
    {
        int id = await SaveAsync("With history", q => q.Enqueue(1, 0, 10));

        QuestionPool? loaded = await new QuestionRepository(NewContext()).GetByIdAsync(id, CancellationToken.None);

        Assert.That(loaded?.QueueEntries, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task GetQueued_ReturnsOnlyInQueue_OrderedByPosition_WithEntries()
    {
        int third = await SaveAsync("Third", q => q.Enqueue(3, 0, 10));
        int first = await SaveAsync("First", q => q.Enqueue(1, 0, 10));
        await SaveAsync("Waiting");
        await SaveAsync("Done", q => { q.Enqueue(4, 0, 10); q.MarkDone(); });
        int second = await SaveAsync("Second", q => q.Enqueue(2, 0, 10));

        IReadOnlyList<QuestionPool> queued = await new QuestionRepository(NewContext()).GetQueuedAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(queued.Select(q => q.Id), Is.EqualTo(new[] { first, second, third }));
            Assert.That(queued.All(q => q.QueueEntries.Count(e => e.IsActive) == 1), Is.True);
        });
    }

    [Test]
    public async Task QueueStateGet_ReturnsTheSeededRow_Tracked()
    {
        ConferenceDbContext context = NewContext();

        QueueState state = await new QueueStateRepository(context).GetAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(state.Id, Is.EqualTo(QueueState.SingletonId));
            Assert.That(context.Entry(state).State, Is.EqualTo(EntityState.Unchanged));
        });
    }
}
