using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>User Story 4: questions are stored in the pool with their rules enforced.</summary>
public class QuestionPersistenceTests : DatabaseTestBase
{
    private const string Audit =
        "'00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now()";

    private async Task<int> SaveAsync(QuestionPool question)
    {
        ConferenceDbContext context = NewContext();
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        return question.Id;
    }

    [Test]
    public async Task SavedQuestion_ReadsBack()
    {
        int id = await SaveAsync(QuestionPool.Create("How do I deploy to Render?", "Ana").Value);

        QuestionPool stored = await NewContext().Questions.SingleAsync(q => q.Id == id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stored.Question, Is.EqualTo("How do I deploy to Render?"));
            Assert.That(stored.AskedBy, Is.EqualTo("Ana"));
            Assert.That(stored.QuestionStatusId, Is.EqualTo(QuestionStatusId.Waiting));
        });
    }

    [Test]
    public async Task AnonymousQuestion_StoresNullAsker()
    {
        int id = await SaveAsync(QuestionPool.Create("Why PostgreSQL?", null).Value);

        QuestionPool stored = await NewContext().Questions.SingleAsync(q => q.Id == id, CancellationToken.None);

        Assert.That(stored.AskedBy, Is.Null);
    }

    [Test]
    public async Task QuestionWithChurch_ReadsBack()
    {
        int id = await SaveAsync(QuestionPool.Create("Why?", "Ana", "Grace Baptist").Value);

        QuestionPool stored = await NewContext().Questions.SingleAsync(q => q.Id == id, CancellationToken.None);
        object? raw = await ScalarAsync(
            $"""SELECT "OtherDetails" ->> 'Church' FROM "question"."QuestionPool" WHERE "Id" = {id}""",
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stored.OtherDetails.Church, Is.EqualTo("Grace Baptist"));
            Assert.That(raw, Is.EqualTo("Grace Baptist"));
        });
    }

    [Test]
    public async Task QuestionWithoutChurch_StoresAnObjectWithNoChurch()
    {
        int id = await SaveAsync(QuestionPool.Create("Why?", null).Value);

        QuestionPool stored = await NewContext().Questions.SingleAsync(q => q.Id == id, CancellationToken.None);
        object? type = await ScalarAsync(
            $"""SELECT jsonb_typeof("OtherDetails") FROM "question"."QuestionPool" WHERE "Id" = {id}""",
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stored.OtherDetails.Church, Is.Null);
            Assert.That(type, Is.EqualTo("object"));
        });
    }

    [Test]
    public async Task NonAsciiChurch_ReadsBackExactly()
    {
        int accented = await SaveAsync(QuestionPool.Create("Why?", null, "Iglesia Bautista Ñ — San José").Value);
        // 60 characters, but more than 60 bytes: the constraint counts characters.
        int longest = await SaveAsync(QuestionPool.Create("Why?", null, new string('Ñ', 60)).Value);

        ConferenceDbContext context = NewContext();
        QuestionPool first = await context.Questions.SingleAsync(q => q.Id == accented, CancellationToken.None);
        QuestionPool second = await context.Questions.SingleAsync(q => q.Id == longest, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(first.OtherDetails.Church, Is.EqualTo("Iglesia Bautista Ñ — San José"));
            Assert.That(second.OtherDetails.Church, Is.EqualTo(new string('Ñ', 60)));
        });
    }

    [Test]
    public async Task NonObjectDetails_IsRejectedByDatabase()
    {
        await AssertSqlFailsAsync(
            $"""INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", "OtherDetails", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ('Why?', 1, '[]'::jsonb, {Audit})""",
            "23514",
            CancellationToken.None);
    }

    [Test]
    public async Task ChurchOver60_IsRejectedByDatabase_And60IsAccepted()
    {
        await AssertSqlFailsAsync(
            $"""INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", "OtherDetails", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ('Why?', 1, jsonb_build_object('Church', repeat('a', 61)), {Audit})""",
            "23514",
            CancellationToken.None);

        int inserted = await ExecuteAsync(
            $"""INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", "OtherDetails", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ('Why?', 1, jsonb_build_object('Church', repeat('a', 60)), {Audit})""",
            CancellationToken.None);

        Assert.That(inserted, Is.EqualTo(1));
    }

    [Test]
    public async Task BlankText_IsRejectedByDatabase()
    {
        await AssertSqlFailsAsync(
            $"""INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ('   ', 1, {Audit})""",
            "23514",
            CancellationToken.None);
    }

    [Test]
    public async Task UnknownStatus_IsRejectedByDatabase()
    {
        await AssertSqlFailsAsync(
            $"""INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES ('Why?', 99, {Audit})""",
            "23503",
            CancellationToken.None);
    }

    [Test]
    public async Task StatusInUse_CannotBeRemoved()
    {
        await SaveAsync(QuestionPool.Create("Why?", null).Value);

        await AssertSqlFailsAsync("""DELETE FROM "reference"."QuestionStatus" WHERE "Id" = 1""", "23503", CancellationToken.None);
    }
}
