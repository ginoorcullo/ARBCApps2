using Conference.Application.Questions;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Feature 013, research R2 and R7: questions from before the feature, and details this version doesn't know (written
/// by a later version), survive every read and every status action.
/// </summary>
public class QuestionOtherDetailsTests : DatabaseTestBase
{
    private const int Limit = 10;
    private const string Audit =
        "'00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now()";

    // One host's view, as in QuestionConcurrencyTests: its own context, repositories and unit of work.
    private sealed class Host(ConferenceDbContext context)
    {
        public QuestionRepository Questions { get; } = new(context);

        public QueueStateRepository States { get; } = new(context);

        public UnitOfWork UnitOfWork { get; } = new(context);
    }

    private Host NewHost() => new(NewContext());

    // A raw insert as another API version would write it; without detailsSql, as the version before feature 013 does.
    private async Task<int> InsertRawAsync(string text, string? detailsSql = null)
    {
        string columns = detailsSql is null ? string.Empty : "\"OtherDetails\", ";
        string values = detailsSql is null ? string.Empty : $"{detailsSql}, ";
        object? id = await ScalarAsync(
            $"""INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", {columns}"CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ('{text}', 1, {values}{Audit}) RETURNING "Id" """,
            CancellationToken.None);
        return (int)(id ?? throw new AssertionException("The insert returned no id."));
    }

    private Task<object?> RawDetailAsync(int id, string key) =>
        ScalarAsync($"""SELECT "OtherDetails" ->> '{key}' FROM "question"."QuestionPool" WHERE "Id" = {id}""", CancellationToken.None);

    private static async Task<QuestionPool> LoadAsync(Host host, int id) =>
        await host.Questions.GetByIdAsync(id, CancellationToken.None)
        ?? throw new AssertionException($"Question {id} can't be loaded.");

    // Loads the question and the queue in a fresh host, applies one action, saves, and checks the unknown key is still there.
    private async Task ActAndCheckAsync(int id, string step, Func<QueueState, QuestionPool, IReadOnlyList<QuestionPool>, Result> action)
    {
        Host host = NewHost();
        QuestionPool question = await LoadAsync(host, id);
        QueueState state = await host.States.GetAsync(CancellationToken.None);
        IReadOnlyList<QuestionPool> queued = await host.Questions.GetQueuedAsync(CancellationToken.None);

        Assert.That(action(state, question, queued).IsSuccess, Is.True, step);
        Assert.That((await host.UnitOfWork.SaveChangesAsync(CancellationToken.None)).IsSuccess, Is.True, step);
        Assert.That(await RawDetailAsync(id, "Future"), Is.EqualTo("keep me"), $"after {step}");
    }

    [Test]
    public async Task PreFeatureRow_ReadsAsNoChurch()
    {
        int id = await InsertRawAsync("From before feature 013");

        object? raw = await ScalarAsync($"""SELECT "OtherDetails"::text FROM "question"."QuestionPool" WHERE "Id" = {id}""", CancellationToken.None);
        QuestionPool loaded = await LoadAsync(NewHost(), id);
        QuestionDto? read = await new QuestionQueries(NewContext()).GetByIdAsync(id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(raw, Is.EqualTo("{}"));
            Assert.That(loaded.OtherDetails.Church, Is.Null);
            Assert.That(read?.Church, Is.Null);
        });
    }

    [Test]
    public async Task UnknownDetail_LoadsWithoutError()
    {
        int id = await InsertRawAsync("From a later version", """'{"Church":"X","Future":"keep me"}'::jsonb""");

        QuestionPool loaded = await LoadAsync(NewHost(), id);
        QuestionDto? read = await new QuestionQueries(NewContext()).GetByIdAsync(id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.OtherDetails.Church, Is.EqualTo("X"));
            Assert.That(read?.Church, Is.EqualTo("X"));
        });
    }

    [Test]
    public async Task UnknownDetail_SurvivesEveryStatusAction()
    {
        int future = await InsertRawAsync("Answered later", """'{"Church":"X","Future":"keep me"}'::jsonb""");
        int rejected = await InsertRawAsync("Rejected later", """'{"Church":"Y","Future":"keep me"}'::jsonb""");
        int other = await InsertRawAsync("Another queued question");

        await ActAndCheckAsync(future, "queue", (state, question, queued) => state.Enqueue(question, queued, Limit));
        await ActAndCheckAsync(future, "send back", (state, question, queued) => state.SendBack(question, queued));
        await ActAndCheckAsync(future, "queue again", (state, question, queued) => state.Enqueue(question, queued, Limit));

        Host setup = NewHost();
        QueueState setupState = await setup.States.GetAsync(CancellationToken.None);
        setupState.Enqueue(await LoadAsync(setup, other), await setup.Questions.GetQueuedAsync(CancellationToken.None), Limit);
        Assert.That((await setup.UnitOfWork.SaveChangesAsync(CancellationToken.None)).IsSuccess, Is.True);

        await ActAndCheckAsync(future, "reorder", (state, _, queued) =>
            state.Reorder(queued.Select(q => q.Id).Reverse().ToArray(), state.Version, queued));
        await ActAndCheckAsync(future, "mark done", (state, question, queued) => state.MarkDone(question, queued));

        await ActAndCheckAsync(rejected, "queue", (state, question, queued) => state.Enqueue(question, queued, Limit));
        await ActAndCheckAsync(rejected, "reject", (state, question, queued) => state.Reject(question, queued));

        await CheckDeferredConstraintsAsync(CancellationToken.None);
        object? futureChurch = await RawDetailAsync(future, "Church");
        object? rejectedChurch = await RawDetailAsync(rejected, "Church");
        Assert.Multiple(() =>
        {
            Assert.That(futureChurch, Is.EqualTo("X"));
            Assert.That(rejectedChurch, Is.EqualTo("Y"));
        });
    }

    [Test]
    public async Task UnknownDetail_SurvivesRejectingAWaitingQuestion()
    {
        int id = await InsertRawAsync("Rejected while waiting", """'{"Church":"X","Future":"keep me"}'::jsonb""");

        // A Waiting question is rejected directly, without QueueState (QueueState.Reject's remarks).
        await ActAndCheckAsync(id, "reject while waiting", (_, question, _) => question.Reject());
    }
}
