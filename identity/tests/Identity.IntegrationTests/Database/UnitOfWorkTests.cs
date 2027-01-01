using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Shared.Domain;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// Expected database failures at save time come back as Result failures, not exceptions: a duplicate email or username, and
/// a hub admin or a role that someone else changed at the same moment. A refresh token used twice at the same moment is in
/// <see cref="RefreshTokenPersistenceTests"/>.
/// </summary>
public class UnitOfWorkTests : DatabaseTestBase
{
    private static User NewUser(string email, string username) =>
        User.Create("Ana", "Reyes", email, username, "hash").Value;

    private async Task<Result> SaveAsync(User user)
    {
        IdentityDbContext context = NewContext();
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
    public async Task HubVersionRaisedByTwo_TheSecondSave_ReturnsChangedByOthers()
    {
        IdentityDbContext first = NewContext();
        IdentityDbContext second = NewContext();
        (await first.Apps.SingleAsync(app => app.Code == App.HubCode, CancellationToken.None)).RaiseVersion();
        (await second.Apps.SingleAsync(app => app.Code == App.HubCode, CancellationToken.None)).RaiseVersion();

        Result firstResult = await new UnitOfWork(first).SaveChangesAsync(CancellationToken.None);
        Result secondResult = await new UnitOfWork(second).SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(firstResult.IsSuccess, Is.True);
            Assert.That(secondResult.Error, Is.EqualTo(AccountErrors.ChangedByOthers));
        });
    }

    // The second change is an UPDATE, a DELETE or an INSERT. The last one has no old row to compare, so there the key refuses.
    [TestCase("Host", "Speaker")]
    [TestCase("Host", null)]
    [TestCase(null, "Speaker")]
    public async Task RoleChangedByTwo_TheSecondSave_ReturnsChangedByOthers(string? before, string? wanted)
    {
        User ana = NewUser("ana@example.com", "ana");
        IdentityDbContext setup = NewContext();
        if (before is not null)
        {
            await TestRoles.GiveAsync(setup, ana, "conference", before);
        }

        setup.Users.Add(ana);
        await setup.SaveChangesAsync(CancellationToken.None);
        IdentityDbContext first = NewContext();
        IdentityDbContext second = NewContext();
        User? seenByFirst = await new UserRepository(first).GetByIdAsync(ana.Id, CancellationToken.None);
        User? seenBySecond = await new UserRepository(second).GetByIdAsync(ana.Id, CancellationToken.None);
        Assert.That(seenByFirst, Is.Not.Null);
        Assert.That(seenBySecond, Is.Not.Null);

        await TestRoles.GiveAsync(first, seenByFirst, "conference", "CoHost");
        if (wanted is null)
        {
            seenBySecond.RemoveRole("conference");
        }
        else
        {
            await TestRoles.GiveAsync(second, seenBySecond, "conference", wanted);
        }

        Result firstResult = await new UnitOfWork(first).SaveChangesAsync(CancellationToken.None);
        Result secondResult = await new UnitOfWork(second).SaveChangesAsync(CancellationToken.None);

        string stored = await NewContext().UserAppRoles
            .Where(role => role.UserId == ana.Id)
            .Select(role => role.RoleName)
            .SingleAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(firstResult.IsSuccess, Is.True);
            Assert.That(secondResult.Error, Is.EqualTo(AccountErrors.ChangedByOthers));
            Assert.That(stored, Is.EqualTo("CoHost"));
        });
    }

    [Test]
    public async Task AnUnexpectedFailure_IsNotHidden()
    {
        // No use case can delete a role someone gets at the same moment, so this is a mistake somewhere, not an answer.
        User user = NewUser("ana@example.com", "ana");
        IdentityDbContext context = NewContext();
        await TestRoles.GiveAsync(context, user, "conference", "Host");
        context.Users.Add(user);
        await ExecuteAsync("""DELETE FROM identity."AppRole" WHERE "AppCode" = 'conference' AND "Name" = 'Host'""", CancellationToken.None);

        Assert.ThrowsAsync<DbUpdateException>(() => new UnitOfWork(context).SaveChangesAsync(CancellationToken.None));
    }
}
