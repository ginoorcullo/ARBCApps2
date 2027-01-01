using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Shared.Domain;

namespace Identity.IntegrationTests.Database;

/// <summary>Every record shows who changed it and when.</summary>
public class AuditInterceptorTests : DatabaseTestBase
{
    private async Task<Guid> SaveUserAsync(IdentityDbContext context)
    {
        User user = User.Create("Ana", "Reyes", "audit@example.com", "audit", "hash").Value;
        await TestRoles.GiveAsync(context, user, "conference", "Host");
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user.Id;
    }

    private Task<User> ReadUserAsync(Guid id) => LoadUserAsync(NewContext(), id);

    private static Task<User> LoadUserAsync(IdentityDbContext context, Guid id) =>
        context.Users.Include(u => u.Details).Include(u => u.Roles).SingleAsync(u => u.Id == id, CancellationToken.None);

    [Test]
    public async Task Insert_SetsCreatedAndUpdatedToCurrentUserAndTime()
    {
        DateTime now = Time.GetUtcNow().UtcDateTime;
        Guid id = await SaveUserAsync(NewContext());

        User stored = await ReadUserAsync(id);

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
        Guid id = await SaveUserAsync(NewContext());

        Time.Advance(TimeSpan.FromMinutes(5));
        TestCurrentUser editor = new(Guid.CreateVersion7());
        IdentityDbContext context = NewContext(editor);
        User user = await LoadUserAsync(context, id);
        user.RecordFailedSignIn(Time.GetUtcNow(), maxAttempts: 5, TimeSpan.FromMinutes(15));
        await context.SaveChangesAsync(CancellationToken.None);

        User stored = await ReadUserAsync(id);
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
        Guid id = await SaveUserAsync(NewContext());

        IdentityDbContext context = NewContext();
        User user = await LoadUserAsync(context, id);
        user.RecordFailedSignIn(Time.GetUtcNow(), maxAttempts: 5, TimeSpan.FromMinutes(15));
        context.Entry(user).Property(nameof(AuditableEntity.CreatedBy)).CurrentValue = Guid.CreateVersion7();
        await context.SaveChangesAsync(CancellationToken.None);

        User stored = await ReadUserAsync(id);
        Assert.That(stored.CreatedBy, Is.EqualTo(CurrentUser.UserId));
    }

    [Test]
    public async Task AnonymousWork_IsRecordedAsSystemIdentity()
    {
        Guid id = await SaveUserAsync(NewContext(new TestCurrentUser(SystemIdentity.Id)));

        User stored = await ReadUserAsync(id);

        Assert.That(stored.CreatedBy, Is.EqualTo(SystemIdentity.Id));
    }

    [Test]
    public async Task StoredDates_AreUtc()
    {
        Guid id = await SaveUserAsync(NewContext());

        User stored = await ReadUserAsync(id);

        Assert.Multiple(() =>
        {
            Assert.That(stored.CreatedDate.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(stored.UpdatedDate.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public async Task DetailsAndRoles_AlsoGetAuditValues()
    {
        Guid id = await SaveUserAsync(NewContext());

        User stored = await ReadUserAsync(id);

        UserAppRole role = stored.Roles.Single();
        Assert.Multiple(() =>
        {
            Assert.That(stored.Details.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(stored.Details.CreatedDate, Is.EqualTo(Time.GetUtcNow().UtcDateTime));
            Assert.That(role.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(role.UpdatedDate, Is.EqualTo(Time.GetUtcNow().UtcDateTime));
        });
    }

    [Test]
    public async Task ReplacingARole_ShowsWhoGaveTheNewOne()
    {
        Guid id = await SaveUserAsync(NewContext());

        TestCurrentUser hubAdmin = new(Guid.CreateVersion7());
        IdentityDbContext context = NewContext(hubAdmin);
        await TestRoles.GiveAsync(context, await LoadUserAsync(context, id), "conference", "Speaker");
        await context.SaveChangesAsync(CancellationToken.None);

        UserAppRole role = (await ReadUserAsync(id)).Roles.Single();
        Assert.Multiple(() =>
        {
            Assert.That(role.RoleName, Is.EqualTo("Speaker"));
            Assert.That(role.CreatedBy, Is.EqualTo(CurrentUser.UserId));
            Assert.That(role.UpdatedBy, Is.EqualTo(hubAdmin.UserId));
        });
    }
}
