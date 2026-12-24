using Conference.Application.Display;
using Conference.Application.Questions;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;

namespace Conference.IntegrationTests.Database;

/// <summary>Read-only question projections: filter, order and shape (FR-005 to FR-008, FR-029).</summary>
public class QuestionQueriesTests : DatabaseTestBase
{
    // Saves one question in its own context, one minute after the previous one, so submission times differ.
    private async Task<int> SaveAsync(string text, Action<QuestionPool>? change = null)
    {
        Time.Advance(TimeSpan.FromMinutes(1));
        QuestionPool question = QuestionPool.Create(text, null).Value;
        change?.Invoke(question);
        ConferenceDbContext context = NewContext();
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        return question.Id;
    }

    private QuestionQueries Queries() => new(NewContext());

    private sealed record Ids(int Waiting1, int Queued2, int Queued1, int Done, int Rejected, int Waiting2);

    // Positions are set directly through the domain; QueueState isn't involved in these read tests.
    private async Task<Ids> SaveOneOfEachAsync() => new(
        await SaveAsync("Waiting, oldest"),
        await SaveAsync("Queued at 2", q => q.Enqueue(2, 0, 10)),
        await SaveAsync("Queued at 1", q => q.Enqueue(1, 0, 10)),
        await SaveAsync("Done", q => { q.Enqueue(3, 0, 10); q.MarkDone(); }),
        await SaveAsync("Rejected", q => q.Reject()),
        await SaveAsync("Waiting, newest"));

    [Test]
    public async Task List_Default_ExcludesRejected_AndOrdersQueueThenWaitingThenDone()
    {
        Ids ids = await SaveOneOfEachAsync();

        IReadOnlyList<QuestionDto> list = await Queries().ListAsync(null, CancellationToken.None);

        Assert.That(
            list.Select(q => q.Id),
            Is.EqualTo(new[] { ids.Queued1, ids.Queued2, ids.Waiting1, ids.Waiting2, ids.Done }));
    }

    [Test]
    public async Task List_Rejected_ReturnsOnlyRejected()
    {
        Ids ids = await SaveOneOfEachAsync();

        IReadOnlyList<QuestionDto> list = await Queries().ListAsync(QuestionStatusId.Rejected, CancellationToken.None);

        Assert.That(list.Select(q => q.Id), Is.EqualTo(new[] { ids.Rejected }));
    }

    [Test]
    public async Task List_SetsPositionOnlyForQueuedQuestions_AndStatusNames()
    {
        Ids ids = await SaveOneOfEachAsync();

        Dictionary<int, QuestionDto> byId = (await Queries().ListAsync(null, CancellationToken.None)).ToDictionary(q => q.Id);

        Assert.Multiple(() =>
        {
            Assert.That(byId[ids.Queued1].Position, Is.EqualTo(1));
            Assert.That(byId[ids.Queued1].Status, Is.EqualTo("InQueue"));
            Assert.That(byId[ids.Queued2].Position, Is.EqualTo(2));
            Assert.That(byId[ids.Waiting1].Position, Is.Null);
            Assert.That(byId[ids.Done].Position, Is.Null);
            Assert.That(byId[ids.Done].Status, Is.EqualTo("Done"));
        });
    }

    [Test]
    public async Task List_EqualSubmissionTimes_AreOrderedById()
    {
        // No Time.Advance between these two, so only the id can order them.
        QuestionPool first = QuestionPool.Create("Same time A", null).Value;
        QuestionPool second = QuestionPool.Create("Same time B", null).Value;
        ConferenceDbContext context = NewContext();
        context.Questions.AddRange(first, second);
        await context.SaveChangesAsync(CancellationToken.None);

        IReadOnlyList<QuestionDto> list = await Queries().ListAsync(QuestionStatusId.Waiting, CancellationToken.None);

        Assert.That(list.Select(q => q.Id), Is.EqualTo(new[] { first.Id, second.Id }.Order()));
    }

    [Test]
    public async Task GetById_ReturnsAnyStatus_IncludingRejected()
    {
        Ids ids = await SaveOneOfEachAsync();

        QuestionDto? rejected = await Queries().GetByIdAsync(ids.Rejected, CancellationToken.None);

        Assert.That(rejected?.Status, Is.EqualTo("Rejected"));
    }

    [Test]
    public async Task GetById_Unknown_ReturnsNull() =>
        Assert.That(await Queries().GetByIdAsync(int.MaxValue, CancellationToken.None), Is.Null);

    // ---------- US5: display ----------

    private async Task SetLiveAsync(bool isLive)
    {
        ConferenceDbContext context = NewContext();
        QueueState state = await new QueueStateRepository(context).GetAsync(CancellationToken.None);
        if (isLive)
        {
            state.GoLive();
        }
        else
        {
            state.GoOff();
        }

        await context.SaveChangesAsync(CancellationToken.None);
    }

    [Test]
    public async Task Display_Off_ShowsNothing_EvenWithQuestionsQueued()
    {
        await SaveOneOfEachAsync();

        DisplayDto display = await Queries().GetDisplayAsync(CancellationToken.None);

        Assert.That(display, Is.EqualTo(DisplayDto.NotShowing(isLive: false)));
    }

    [Test]
    public async Task Display_LiveWithEmptyQueue_ShowsNothing_ButSaysLive()
    {
        await SaveAsync("Only waiting");
        await SetLiveAsync(true);

        DisplayDto display = await Queries().GetDisplayAsync(CancellationToken.None);

        Assert.That(display, Is.EqualTo(DisplayDto.NotShowing(isLive: true)));
    }

    [Test]
    public async Task Display_Live_ShowsPositionOne_TextAndAskerOnly()
    {
        await SaveOneOfEachAsync();
        await SetLiveAsync(true);

        DisplayDto display = await Queries().GetDisplayAsync(CancellationToken.None);

        // "Queued at 1" was saved without an asker, so the asker is null (anonymous).
        Assert.That(display, Is.EqualTo(new DisplayDto(true, true, "Queued at 1", null)));
    }

    // ---------- US6: queue view ----------

    [Test]
    public async Task Queue_ReturnsVersion_Switch_AndOnlyQueuedByPosition()
    {
        Ids ids = await SaveOneOfEachAsync();
        await SetLiveAsync(true);

        QueueDto queue = await Queries().GetQueueAsync(10, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(queue.Version, Is.Zero, "positions were set directly, not through QueueState");
            Assert.That(queue.IsDisplayLive, Is.True);
            Assert.That(queue.MaxActive, Is.EqualTo(10));
            Assert.That(queue.Questions.Select(q => q.Id), Is.EqualTo(new[] { ids.Queued1, ids.Queued2 }));
        });
    }

    // ---------- Feature 013: the guest's church ----------

    private async Task<int> SaveWithChurchAsync(string text, string? askedBy, string? church, Action<QuestionPool>? change = null)
    {
        Time.Advance(TimeSpan.FromMinutes(1));
        QuestionPool question = QuestionPool.Create(text, askedBy, church).Value;
        change?.Invoke(question);
        ConferenceDbContext context = NewContext();
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        return question.Id;
    }

    [Test]
    public async Task HostReads_CarryTheChurch_OrNull()
    {
        int withChurch = await SaveWithChurchAsync("With church", "Ana", "Grace Baptist", q => q.Enqueue(1, 0, 10));
        int without = await SaveWithChurchAsync("Without church", "Ben", null);

        Dictionary<int, QuestionDto> listed = (await Queries().ListAsync(null, CancellationToken.None)).ToDictionary(q => q.Id);
        QuestionDto? single = await Queries().GetByIdAsync(withChurch, CancellationToken.None);
        QueueDto queue = await Queries().GetQueueAsync(10, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(listed[withChurch].Church, Is.EqualTo("Grace Baptist"));
            Assert.That(listed[without].Church, Is.Null);
            Assert.That(single?.Church, Is.EqualTo("Grace Baptist"));
            Assert.That(queue.Questions.Single().Church, Is.EqualTo("Grace Baptist"));
        });
    }

    [TestCase("Ana")]
    [TestCase(null)]
    public async Task Display_NeverCarriesTheChurch(string? askedBy)
    {
        await SaveWithChurchAsync("On screen", askedBy, "Grace Baptist", q => q.Enqueue(1, 0, 10));
        await SetLiveAsync(true);

        DisplayDto display = await Queries().GetDisplayAsync(CancellationToken.None);

        // Spec FR-010: the question and the name only; a church-only question shows as anonymous.
        Assert.That(display, Is.EqualTo(new DisplayDto(true, true, "On screen", askedBy)));
    }

    [Test]
    public async Task Switch_ReflectsTheStoredValue()
    {
        DisplaySwitchDto before = await Queries().GetSwitchAsync(CancellationToken.None);
        await SetLiveAsync(true);
        DisplaySwitchDto after = await Queries().GetSwitchAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(before.IsLive, Is.False);
            Assert.That(after.IsLive, Is.True);
        });
    }
}
