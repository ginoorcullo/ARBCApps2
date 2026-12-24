using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;
using Conference.Domain.Users;
using Conference.Infrastructure.Persistence;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>User Story 6: every record shows who changed it and when.</summary>
public class AuditInterceptorTests : DatabaseTestBase
{
    private async Task<int> SaveQuestionAsync(ConferenceDbContext context, Action<QuestionPool>? change = null)
    {
        QuestionPool question = QuestionPool.Create("Why PostgreSQL?", null).Value;
        change?.Invoke(question);
        context.Questions.Add(question);
        await context.SaveChangesAsync(CancellationToken.None);
        return question.Id;
    }

    private Task<QuestionPool> ReadQuestionAsync(int id) =>
        NewContext().Questions.Include(q => q.QueueEntries).SingleAsync(q => q.Id == id, CancellationToken.None);

    [Test]
    public async Task Insert_SetsCreatedAndUpdatedToCurrentUserAndTime()
    {
        DateTime now = Time.GetUtcNow().UtcDateTime;
        int id = await SaveQuestionAsync(NewContext());

        QuestionPool stored = await ReadQuestionAsync(id);

        Assert.Multiple(() =>
        {
            Assert.That(stored.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(stored.UpdatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(stored.CreatedDate, Is.EqualTo(now));
            Assert.That(stored.UpdatedDate, Is.EqualTo(now));
        });
    }

    [Test]
    public async Task Update_ChangesUpdatedOnly()
    {
        DateTime created = Time.GetUtcNow().UtcDateTime;
        int id = await SaveQuestionAsync(NewContext());

        Time.Advance(TimeSpan.FromMinutes(5));
        TestCurrentUser editor = new(Guid.CreateVersion7());
        ConferenceDbContext context = NewContext(editor);
        QuestionPool question = await context.Questions.SingleAsync(q => q.Id == id, CancellationToken.None);
        question.Reject();
        await context.SaveChangesAsync(CancellationToken.None);

        QuestionPool stored = await ReadQuestionAsync(id);
        Assert.Multiple(() =>
        {
            Assert.That(stored.CreatedDate, Is.EqualTo(created));
            Assert.That(stored.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(stored.UpdatedDate, Is.EqualTo(created.AddMinutes(5)));
            Assert.That(stored.UpdatedBy, Is.EqualTo(editor.UserId));
        });
    }

    [Test]
    public async Task Update_CannotOverwriteCreatedValues()
    {
        int id = await SaveQuestionAsync(NewContext());

        ConferenceDbContext context = NewContext();
        QuestionPool question = await context.Questions.SingleAsync(q => q.Id == id, CancellationToken.None);
        question.Reject();
        context.Entry(question).Property(nameof(AuditableEntity.CreatedBy)).CurrentValue = Guid.CreateVersion7();
        await context.SaveChangesAsync(CancellationToken.None);

        QuestionPool stored = await ReadQuestionAsync(id);
        Assert.That(stored.CreatedBy, Is.EqualTo(CurrentUser.UserId));
    }

    [Test]
    public async Task AnonymousWork_IsRecordedAsSystemIdentity()
    {
        int id = await SaveQuestionAsync(NewContext(new TestCurrentUser(SystemIdentity.Id)));

        QuestionPool stored = await ReadQuestionAsync(id);

        Assert.That(stored.CreatedBy, Is.EqualTo(SystemIdentity.Id));
    }

    [Test]
    public async Task StoredDates_AreUtc()
    {
        int id = await SaveQuestionAsync(NewContext());

        QuestionPool stored = await ReadQuestionAsync(id);

        Assert.Multiple(() =>
        {
            Assert.That(stored.CreatedDate.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(stored.UpdatedDate.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public async Task UserDetailsAndQueueEntries_AlsoGetAuditValues()
    {
        User user = User.Create("Ana", "Reyes", "audit@example.com", "audit", AccessId.Host, "hash").Value;
        ConferenceDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        int questionId = await SaveQuestionAsync(NewContext(), q => q.Enqueue(1, 0, 10));

        User storedUser = await NewContext().Users.Include(u => u.Details).SingleAsync(u => u.Id == user.Id, CancellationToken.None);
        QuestionQueue entry = (await ReadQuestionAsync(questionId)).QueueEntries.Single();

        Assert.Multiple(() =>
        {
            Assert.That(storedUser.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(storedUser.Details.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(storedUser.Details.CreatedDate, Is.EqualTo(Time.GetUtcNow().UtcDateTime));
            Assert.That(entry.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(entry.UpdatedDate, Is.EqualTo(Time.GetUtcNow().UtcDateTime));
        });
    }
}
