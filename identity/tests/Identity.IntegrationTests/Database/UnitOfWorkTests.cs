using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shared.Domain;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// Expected database failures at save time come back as Result failures, not exceptions: a duplicate email or username.
/// A refresh token used twice at the same moment is in <see cref="RefreshTokenPersistenceTests"/>.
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
