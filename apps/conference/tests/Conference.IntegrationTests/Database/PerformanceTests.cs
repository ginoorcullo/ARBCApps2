using System.Diagnostics;
using Conference.Domain.Questions;
using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>SC-005: storing or reading one question stays under 1 second with 10,000 stored questions.</summary>
[Category("Slow")]
public class PerformanceTests : DatabaseTestBase
{
    [Test]
    public async Task SaveAndReadOne_With10000Questions_EachUnderOneSecond()
    {
        await ExecuteAsync(
            """
            INSERT INTO "question"."QuestionPool" ("Question", "QuestionStatusId", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
            SELECT 'Question ' || g, 1, '00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now()
            FROM generate_series(1, 10000) AS g
            """,
            CancellationToken.None);

        Stopwatch save = Stopwatch.StartNew();
        ConferenceDbContext context = NewContext();
        QuestionPool question = QuestionPool.Create("How fast is this?", null).Value;
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        save.Stop();

        Stopwatch read = Stopwatch.StartNew();
        QuestionPool stored = await NewContext().Questions.SingleAsync(q => q.Id == question.Id, CancellationToken.None);
        read.Stop();

        Assert.Multiple(() =>
        {
            Assert.That(stored.Question, Is.EqualTo("How fast is this?"));
            Assert.That(save.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)), "save");
            Assert.That(read.Elapsed, Is.LessThan(TimeSpan.FromSeconds(1)), "read");
        });
    }
}
