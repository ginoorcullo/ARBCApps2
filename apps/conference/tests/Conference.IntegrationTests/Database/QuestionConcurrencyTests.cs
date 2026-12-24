using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Two hosts at once (FR-026, SC-004): each "host" is its own context, loading before either saves. The queue state
/// row and the question rows carry concurrency tokens, so the second save is refused instead of breaking the queue.
/// </summary>
/// <remarks>
/// The contexts share the test's transaction, but EF wraps each save in a savepoint, so PostgreSQL gives every saved
/// row a new <c>xmin</c>, and the other context's stale <c>xmin</c> no longer matches.
/// </remarks>
public class QuestionConcurrencyTests : DatabaseTestBase
{
    private const int Limit = 10;

    // One host's view of the database: its own context, repositories and unit of work.
    private sealed class Host(ConferenceDbContext context)
    {
        public QuestionRepository Questions { get; } = new(context);

        public QueueStateRepository States { get; } = new(context);

        public UnitOfWork UnitOfWork { get; } = new(context);
    }

    private Host NewHost() => new(NewContext());

    private static async Task<QuestionPool> LoadAsync(Host host, int id) =>
        await host.Questions.GetByIdAsync(id, CancellationToken.None)
        ?? throw new AssertionException($"Question {id} was saved by the test but can't be loaded.");

    private async Task<int> AddWaitingAsync(string text)
    {
        Host setup = NewHost();
        QuestionPool question = QuestionPool.Create(text, null).Value;
        setup.Questions.Add(question);
        Assert.That((await setup.UnitOfWork.SaveChangesAsync(CancellationToken.None)).IsSuccess, Is.True);
        return question.Id;
    }

    private async Task<int> AddQueuedAsync(string text)
    {
        int id = await AddWaitingAsync(text);
        Host setup = NewHost();
        QuestionPool question = await LoadAsync(setup, id);
        QueueState state = await setup.States.GetAsync(CancellationToken.None);
        Assert.That(state.Enqueue(question, await setup.Questions.GetQueuedAsync(CancellationToken.None), Limit).IsSuccess, Is.True);
        Assert.That((await setup.UnitOfWork.SaveChangesAsync(CancellationToken.None)).IsSuccess, Is.True);
        return id;
    }

    private async Task<int?[]> ActivePositionsAsync() =>
        await NewContext().QueueEntries.Where(e => e.IsActive).OrderBy(e => e.Priority).Select(e => e.Priority).ToArrayAsync(CancellationToken.None);

    [Test]
    public async Task TwoHostsQueueAtNineOfTen_OnlyOneGetsIn_AndPositionsStay1To10()
    {
        for (int i = 1; i <= Limit - 1; i++)
        {
            await AddQueuedAsync($"Queued {i}");
        }

        int forA = await AddWaitingAsync("Host A queues this");
        int forB = await AddWaitingAsync("Host B queues this");

        // Both load everything before either saves.
        Host a = NewHost();
        Host b = NewHost();
        QuestionPool questionA = await LoadAsync(a, forA);
        QuestionPool questionB = await LoadAsync(b, forB);
        QueueState stateA = await a.States.GetAsync(CancellationToken.None);
        QueueState stateB = await b.States.GetAsync(CancellationToken.None);
        Result enqueueA = stateA.Enqueue(questionA, await a.Questions.GetQueuedAsync(CancellationToken.None), Limit);
        Result enqueueB = stateB.Enqueue(questionB, await b.Questions.GetQueuedAsync(CancellationToken.None), Limit);

        Result saveA = await a.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        Result saveB = await b.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            // Each saw 9 of 10, so the domain let both through; the database refuses the second.
            Assert.That(enqueueA.IsSuccess && enqueueB.IsSuccess, Is.True);
            Assert.That(saveA.IsSuccess, Is.True);
            Assert.That(saveB.Error, Is.EqualTo(QuestionErrors.QueueChanged));
        });
        Assert.That(await ActivePositionsAsync(), Is.EqualTo(Enumerable.Range(1, Limit).Select(p => (int?)p)));
        Assert.DoesNotThrowAsync(() => CheckDeferredConstraintsAsync(CancellationToken.None));
    }

    [Test]
    public async Task OneHostMarksFirstDone_OtherQueues_NeverLeavesAGap()
    {
        int first = await AddQueuedAsync("First");
        await AddQueuedAsync("Second");
        int waiting = await AddWaitingAsync("Queued by host B");

        Host a = NewHost();
        Host b = NewHost();
        QuestionPool toFinish = await LoadAsync(a, first);
        QuestionPool toQueue = await LoadAsync(b, waiting);
        QueueState stateA = await a.States.GetAsync(CancellationToken.None);
        QueueState stateB = await b.States.GetAsync(CancellationToken.None);
        stateA.MarkDone(toFinish, await a.Questions.GetQueuedAsync(CancellationToken.None));
        // B still sees 2 queued, so it would put its question at 3; after A's save that would leave 1 and 3.
        stateB.Enqueue(toQueue, await b.Questions.GetQueuedAsync(CancellationToken.None), Limit);

        Result saveA = await a.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        Result saveB = await b.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(saveA.IsSuccess, Is.True);
            Assert.That(saveB.Error, Is.EqualTo(QuestionErrors.QueueChanged));
        });
        Assert.That(await ActivePositionsAsync(), Is.EqualTo(new int?[] { 1 }));
        Assert.DoesNotThrowAsync(() => CheckDeferredConstraintsAsync(CancellationToken.None));
    }

    [Test]
    public async Task ReversingAQueueOfFour_InOneSave_Succeeds()
    {
        int[] ids = [await AddQueuedAsync("1"), await AddQueuedAsync("2"), await AddQueuedAsync("3"), await AddQueuedAsync("4")];

        Host host = NewHost();
        QueueState state = await host.States.GetAsync(CancellationToken.None);
        Result reordered = state.Reorder(ids.Reverse().ToArray(), state.Version, await host.Questions.GetQueuedAsync(CancellationToken.None));
        Result saved = await host.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        // Every row moves through a position another row still holds; only the deferred constraint allows that.
        Assert.Multiple(() =>
        {
            Assert.That(reordered.IsSuccess, Is.True);
            Assert.That(saved.IsSuccess, Is.True);
        });
        Assert.DoesNotThrowAsync(() => CheckDeferredConstraintsAsync(CancellationToken.None));
        int[] stored = await NewContext().QueueEntries
            .Where(e => e.IsActive)
            .OrderBy(e => e.Priority)
            .Select(e => e.QuestionPoolId)
            .ToArrayAsync(CancellationToken.None);
        Assert.That(stored, Is.EqualTo(ids.Reverse()));
    }

    [Test]
    public async Task TwoHostsSaveOrdersFromTheSameVersion_SecondGetsQueueChanged()
    {
        int a = await AddQueuedAsync("A"), b = await AddQueuedAsync("B"), c = await AddQueuedAsync("C");

        Host first = NewHost();
        Host second = NewHost();
        QueueState stateFirst = await first.States.GetAsync(CancellationToken.None);
        QueueState stateSecond = await second.States.GetAsync(CancellationToken.None);
        stateFirst.Reorder([c, a, b], stateFirst.Version, await first.Questions.GetQueuedAsync(CancellationToken.None));
        stateSecond.Reorder([b, c, a], stateSecond.Version, await second.Questions.GetQueuedAsync(CancellationToken.None));

        Result saveFirst = await first.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        Result saveSecond = await second.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(saveFirst.IsSuccess, Is.True);
            Assert.That(saveSecond.Error, Is.EqualTo(QuestionErrors.QueueChanged));
        });
        Assert.DoesNotThrowAsync(() => CheckDeferredConstraintsAsync(CancellationToken.None));
    }

    [Test]
    public async Task OneHostQueues_OtherRejectsSameWaitingQuestion_ExactlyOneSucceeds()
    {
        int id = await AddWaitingAsync("Queue or reject?");

        Host queuer = NewHost();
        Host rejecter = NewHost();
        QuestionPool forQueue = await LoadAsync(queuer, id);
        QuestionPool forReject = await LoadAsync(rejecter, id);
        QueueState state = await queuer.States.GetAsync(CancellationToken.None);
        state.Enqueue(forQueue, await queuer.Questions.GetQueuedAsync(CancellationToken.None), Limit);
        forReject.Reject();

        Result rejectSave = await rejecter.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        Result queueSave = await queuer.UnitOfWork.SaveChangesAsync(CancellationToken.None);

        // Either conflict code is acceptable (spec US3-7): both are 409 "reload and try again".
        Assert.Multiple(() =>
        {
            Assert.That(rejectSave.IsSuccess, Is.True);
            Assert.That(queueSave.Error, Is.EqualTo(QuestionErrors.ChangedByOthers).Or.EqualTo(QuestionErrors.QueueChanged));
        });
        Assert.That(await ActivePositionsAsync(), Is.Empty);
        Assert.DoesNotThrowAsync(() => CheckDeferredConstraintsAsync(CancellationToken.None));
    }
}
