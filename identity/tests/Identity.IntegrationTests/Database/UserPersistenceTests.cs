using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Identity.IntegrationTests.Database;

/// <summary>Accounts are stored safely and uniquely.</summary>
public class UserPersistenceTests : DatabaseTestBase
{
    private const string Password = "Pa$$w0rd";
    private readonly AspNetPasswordHasher _hasher = new();

    private User NewUser(string email = "ana@example.com", string username = "ana") =>
        User.Create("Ana", "Reyes", email, username, _hasher.Hash(Password)).Value;

    private async Task SaveAsync(User user)
    {
        IdentityDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
    }

    // Assert.ThrowsAsync fails the test when nothing is thrown, so the `!` on its result below is safe.
    private static string SqlStateOf(DbUpdateException exception) =>
        exception.InnerException is PostgresException postgres ? postgres.SqlState : "(not a PostgresException)";

    [Test]
    public async Task SavedUser_ReadsBackWithHashedPassword()
    {
        User user = NewUser();
        await SaveAsync(user);

        User stored = await NewContext().Users.Include(u => u.Details).SingleAsync(u => u.Id == user.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stored.FirstName, Is.EqualTo("Ana"));
            Assert.That(stored.Email, Is.EqualTo("ana@example.com"));
            Assert.That(stored.IsActive, Is.True);
            Assert.That(stored.Details.Password, Is.Not.EqualTo(Password));
            Assert.That(_hasher.Verify(stored.Details.Password, Password), Is.True);
        });
    }

    [Test]
    public async Task DuplicateEmail_InAnyCase_IsRejected()
    {
        await SaveAsync(NewUser(email: "ana@example.com", username: "ana"));

        DbUpdateException exception = Assert.ThrowsAsync<DbUpdateException>(
            () => SaveAsync(NewUser(email: "ANA@example.com", username: "ana2")))!;

        Assert.That(SqlStateOf(exception), Is.EqualTo("23505"));
    }

    [Test]
    public async Task DuplicateUsername_InAnyCase_IsRejected()
    {
        await SaveAsync(NewUser(email: "ana@example.com", username: "ana"));

        DbUpdateException exception = Assert.ThrowsAsync<DbUpdateException>(
            () => SaveAsync(NewUser(email: "other@example.com", username: "ANA")))!;

        Assert.That(SqlStateOf(exception), Is.EqualTo("23505"));
    }

    [Test]
    public async Task DeletingUser_AlsoDeletesDetails()
    {
        User user = NewUser();
        await SaveAsync(user);

        IdentityDbContext context = NewContext();
        User stored = await context.Users.Include(u => u.Details).SingleAsync(u => u.Id == user.Id, CancellationToken.None);
        context.Users.Remove(stored);
        await context.SaveChangesAsync(CancellationToken.None);

        bool detailsLeft = await NewContext().UserDetails.AnyAsync(d => d.UserId == user.Id, CancellationToken.None);
        Assert.That(detailsLeft, Is.False);
    }
}
