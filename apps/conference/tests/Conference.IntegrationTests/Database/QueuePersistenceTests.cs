using Conference.Domain.Questions;
using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>User Story 5: the database enforces the queue's invariants even for raw SQL (SC-004).</summary>
public class QueuePersistenceTests : DatabaseTestBase
{
    private const string Audit =
        "'00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now()";

    private async Task<int> SaveQuestionAsync(Action<QuestionPool>? change = null)
    {
        QuestionPool question = QuestionPool.Create("How do I deploy to Render?", "Ana").Value;
        change?.Invoke(question);
        ConferenceDbContext context = NewContext();
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        return question.Id;
    }

    private static string InsertEntry(int questionId, string priority, bool isActive) =>
        $"""INSERT INTO "question"."QuestionQueue" ("QuestionPoolId", "Priority", "IsActive", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ({questionId}, {priority}, {(isActive ? "true" : "false")}, {Audit})""";

    [Test]
    public async Task EnqueuedQuestion_StoresOneActiveEntry()
    {
        int id = await SaveQuestionAsync(q => q.Enqueue(1, 0, 10));

        QuestionPool stored = await NewContext().Questions.Include(q => q.QueueEntries).SingleAsync(q => q.Id == id, CancellationToken.None);

        QuestionQueue entry = stored.QueueEntries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.IsActive, Is.True);
            Assert.That(entry.Priority, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task MarkDone_StoresInactiveEntryAndKeepsIt()
    {
        int id = await SaveQuestionAsync(q => q.Enqueue(1, 0, 10));

        ConferenceDbContext context = NewContext();
        QuestionPool question = await context.Questions.Include(q => q.QueueEntries).SingleAsync(q => q.Id == id, CancellationToken.None);
        question.MarkDone();
        await context.SaveChangesAsync(CancellationToken.None);

        QuestionQueue entry = await NewContext().QueueEntries.SingleAsync(e => e.QuestionPoolId == id, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(entry.IsActive, Is.False);
            Assert.That(entry.Priority, Is.Null);
        });
    }

    [Test]
    public async Task PriorityAndActiveMismatch_IsRejected()
    {
        int id = await SaveQuestionAsync();

        await AssertSqlFailsAsync(InsertEntry(id, "NULL", isActive: true), "23514", CancellationToken.None);
        await AssertSqlFailsAsync(InsertEntry(id, "3", isActive: false), "23514", CancellationToken.None);
        await AssertSqlFailsAsync(InsertEntry(id, "0", isActive: true), "23514", CancellationToken.None);
    }

    [Test]
    public async Task TwoActiveEntriesForOneQuestion_AreRejected()
    {
        int id = await SaveQuestionAsync();
        await ExecuteAsync(InsertEntry(id, "1", isActive: true), CancellationToken.None);

        await AssertSqlFailsAsync(InsertEntry(id, "2", isActive: true), "23505", CancellationToken.None);
    }

    [Test]
    public async Task SamePriorityOnTwoActiveEntries_IsRejected()
    {
        int first = await SaveQuestionAsync();
        int second = await SaveQuestionAsync();
        await ExecuteAsync(InsertEntry(first, "1", isActive: true), CancellationToken.None);

        // The constraint is deferred to commit, and tests never commit, so check it at the statement (research R2).
        // SET CONSTRAINTS finds names through search_path, which doesn't include "question", so qualify it.
        await AssertSqlFailsAsync(
            $"""SET CONSTRAINTS question."EX_QuestionQueue_Priority_Active" IMMEDIATE; {InsertEntry(second, "1", isActive: true)}""",
            "23P01",
            CancellationToken.None);
    }

    [Test]
    public async Task ShiftingActivePriorities_InOneStatementSequence_IsValid()
    {
        int first = await SaveQuestionAsync();
        int second = await SaveQuestionAsync();
        await ExecuteAsync(InsertEntry(first, "1", isActive: true), CancellationToken.None);
        await ExecuteAsync(InsertEntry(second, "2", isActive: true), CancellationToken.None);

        // The first update leaves two entries at 2 for a moment, which a unique index would refuse.
        await ExecuteAsync($"""UPDATE question."QuestionQueue" SET "Priority" = 2 WHERE "QuestionPoolId" = {first}""", CancellationToken.None);
        await ExecuteAsync($"""UPDATE question."QuestionQueue" SET "Priority" = 1 WHERE "QuestionPoolId" = {second}""", CancellationToken.None);

        Assert.DoesNotThrowAsync(() => CheckDeferredConstraintsAsync(CancellationToken.None));
    }

    [Test]
    public async Task InactiveHistoryEntries_AreAllowed()
    {
        int id = await SaveQuestionAsync();

        await ExecuteAsync(InsertEntry(id, "NULL", isActive: false), CancellationToken.None);
        await ExecuteAsync(InsertEntry(id, "NULL", isActive: false), CancellationToken.None);

        int count = await NewContext().QueueEntries.CountAsync(e => e.QuestionPoolId == id, CancellationToken.None);
        Assert.That(count, Is.EqualTo(2));
    }

    [Test]
    public async Task QuestionWithQueueEntries_CannotBeDeleted()
    {
        int id = await SaveQuestionAsync(q => q.Enqueue(1, 0, 10));

        await AssertSqlFailsAsync($"""DELETE FROM "question"."QuestionPool" WHERE "Id" = {id}""", "23503", CancellationToken.None);
    }
}
