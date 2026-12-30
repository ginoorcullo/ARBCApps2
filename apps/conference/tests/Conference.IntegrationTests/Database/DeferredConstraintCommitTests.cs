using Conference.Domain.Questions;
using Conference.Infrastructure.Persistence;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Shared.Domain;
using Shared.Infrastructure;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// The deferred priority constraint fails at the real commit, and <see cref="UnitOfWork"/> still maps it to
/// <c>Queue.Changed</c> (research R2). Deliberately not a <see cref="DatabaseTestBase"/>: that base never commits.
/// A failed commit leaves nothing behind, so the shared database stays clean.
/// </summary>
public class DeferredConstraintCommitTests
{
    private static ConferenceDbContext NewCommittingContext()
    {
        DbContextOptions<ConferenceDbContext> options = new DbContextOptionsBuilder<ConferenceDbContext>()
            .UseNpgsql(PostgresFixture.ConnectionString)
            .AddInterceptors(new AuditInterceptor(
                new TestCurrentUser(SystemIdentity.Id),
                new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))))
            .Options;
        return new ConferenceDbContext(options);
    }

    [Test]
    public async Task DuplicateActivePriority_FailsAtCommit_ReturnsQueueChanged_AndStoresNothing()
    {
        await using ConferenceDbContext context = NewCommittingContext();
        int questionsBefore = await context.Questions.CountAsync(CancellationToken.None);
        QuestionPool a = QuestionPool.Create("Commit test A?", null).Value;
        QuestionPool b = QuestionPool.Create("Commit test B?", null).Value;
        a.Enqueue(1, 0, 10);
        b.Enqueue(1, 0, 10);
        context.Questions.AddRange(a, b);

        // Every insert succeeds; the duplicate is only found when SaveChanges commits its transaction. Checked on
        // 2026-11-17: the commit failure arrives as a bare PostgresException (23P01), not wrapped in
        // DbUpdateException, so UnitOfWork needs its separate PostgresException catch.
        Result result = await new UnitOfWork(context).SaveChangesAsync(CancellationToken.None);

        await using ConferenceDbContext check = NewCommittingContext();
        int questionsAfter = await check.Questions.CountAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChanged));
            Assert.That(questionsAfter, Is.EqualTo(questionsBefore));
        });
    }
}
