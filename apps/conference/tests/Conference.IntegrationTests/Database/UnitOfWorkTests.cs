using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Domain.Users;
using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Expected database failures at save time come back as Result failures, not exceptions: duplicate email/username
/// (feature 004, research R8) and question/queue conflicts, mapped by which entity conflicted (feature 005, R2, R4).
/// </summary>
public class UnitOfWorkTests : DatabaseTestBase
{
    private static User NewUser(string email, string username) =>
        User.Create("Ana", "Reyes", email, username, AccessId.Host, "hash").Value;

    private async Task<Result> SaveAsync(User user)
    {
        ConferenceDbContext context = NewContext();
        context.Users.Add(user);
        return await new UnitOfWork(context).SaveChangesAsync(CancellationToken.None);
    }

    [Test]
    public async Task NormalSave_Succeeds()
    {
        Result result = await SaveAsync(NewUser("ana@example.com", "ana"));

        Assert.That(result.IsSuccess, Is.True);
    }

    [Test]
    public async Task DuplicateEmailInOtherCase_ReturnsEmailInUse()
    {
        await SaveAsync(NewUser("ana@example.com", "ana"));

        Result result = await SaveAsync(NewUser("ANA@example.com", "ana2"));

        Assert.That(result.Error, Is.EqualTo(AuthErrors.EmailInUse));
    }

    [Test]
    public async Task DuplicateUsernameInOtherCase_ReturnsUsernameTaken()
    {
        await SaveAsync(NewUser("ana@example.com", "ana"));

        Result result = await SaveAsync(NewUser("other@example.com", "Ana"));

        Assert.That(result.Error, Is.EqualTo(AuthErrors.UsernameTaken));
    }

    [Test]
    public async Task QueueStateChangedByTwoContexts_SecondGetsQueueChanged()
    {
        // Both load the row before either saves, like two hosts changing the queue at the same moment.
        ConferenceDbContext first = NewContext();
        ConferenceDbContext second = NewContext();
        QueueState firstCopy = await first.QueueState.SingleAsync(CancellationToken.None);
        QueueState secondCopy = await second.QueueState.SingleAsync(CancellationToken.None);
        first.Entry(firstCopy).Property(s => s.Version).CurrentValue = 1;
        second.Entry(secondCopy).Property(s => s.Version).CurrentValue = 1;

        Result firstSave = await new UnitOfWork(first).SaveChangesAsync(CancellationToken.None);
        Result secondSave = await new UnitOfWork(second).SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(firstSave.IsSuccess, Is.True);
            Assert.That(secondSave.Error, Is.EqualTo(QuestionErrors.QueueChanged));
        });
    }

    [Test]
    public async Task QuestionChangedByTwoContexts_SecondGetsChangedByOthers()
    {
        QuestionPool question = QuestionPool.Create("How do I deploy to Render?", "Ana").Value;
        ConferenceDbContext setup = NewContext();
        setup.Questions.Add(question);
        await setup.SaveChangesAsync(CancellationToken.None);

        ConferenceDbContext first = NewContext();
        ConferenceDbContext second = NewContext();
        QuestionPool firstCopy = await first.Questions.SingleAsync(q => q.Id == question.Id, CancellationToken.None);
        QuestionPool secondCopy = await second.Questions.SingleAsync(q => q.Id == question.Id, CancellationToken.None);
        firstCopy.Reject();
        secondCopy.Reject();

        Result firstSave = await new UnitOfWork(first).SaveChangesAsync(CancellationToken.None);
        Result secondSave = await new UnitOfWork(second).SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(firstSave.IsSuccess, Is.True);
            Assert.That(secondSave.Error, Is.EqualTo(QuestionErrors.ChangedByOthers));
        });
    }

    [Test]
    public async Task DuplicateActivePriority_ReturnsQueueChanged()
    {
        // Tests never commit, so make the deferred constraint check at the statement; the violation then arrives
        // inside DbUpdateException. DeferredConstraintCommitTests covers the real commit.
        await ExecuteAsync("""SET CONSTRAINTS question."EX_QuestionQueue_Priority_Active" IMMEDIATE""", CancellationToken.None);
        QuestionPool a = QuestionPool.Create("First?", null).Value;
        QuestionPool b = QuestionPool.Create("Second?", null).Value;
        a.Enqueue(1, 0, 10);
        b.Enqueue(1, 0, 10);
        ConferenceDbContext context = NewContext();
        context.Questions.AddRange(a, b);

        Result result = await new UnitOfWork(context).SaveChangesAsync(CancellationToken.None);

        Assert.That(result.Error, Is.EqualTo(QuestionErrors.QueueChanged));
    }
}
