using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Identity.IntegrationTests.Database;

/// <summary>Reset codes are stored as unique hashes, counted by creation time, and go away with their user.</summary>
public class PasswordResetCodePersistenceTests : DatabaseTestBase
{
    private async Task<User> SaveUserAsync()
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "ana", "hash").Value;
        IdentityDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    private async Task<PasswordResetCode> SaveCodeAsync(Guid userId, char hashCharacter, bool requestedByAdmin = false)
    {
        PasswordResetCode code = PasswordResetCode.Issue(userId, new string(hashCharacter, 64), Time.GetUtcNow().AddMinutes(30), requestedByAdmin);
        IdentityDbContext context = NewContext();
        context.PasswordResetCodes.Add(code);
        await context.SaveChangesAsync(CancellationToken.None);
        return code;
    }

    [Test]
    public async Task DuplicateHash_IsRejected()
    {
        User user = await SaveUserAsync();
        await SaveCodeAsync(user.Id, 'a');

        DbUpdateException exception = Assert.ThrowsAsync<DbUpdateException>(() => SaveCodeAsync(user.Id, 'a'))!;

        // Assert.ThrowsAsync fails the test when nothing is thrown, so exception is non-null here.
        Assert.That((exception.InnerException as PostgresException)?.SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    [Test]
    public async Task GetByHashAsync_FindsTheCode()
    {
        User user = await SaveUserAsync();
        PasswordResetCode saved = await SaveCodeAsync(user.Id, 'b', requestedByAdmin: true);
        PasswordResetCodeRepository repository = new(NewContext());

        PasswordResetCode? found = await repository.GetByHashAsync(new string('b', 64), CancellationToken.None);
        PasswordResetCode? missing = await repository.GetByHashAsync(new string('z', 64), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found?.Id, Is.EqualTo(saved.Id));
            Assert.That(found?.ExpiresAt, Is.EqualTo(saved.ExpiresAt));
            Assert.That(found?.RequestedByAdmin, Is.True);
            Assert.That(missing, Is.Null);
        });
    }

    [Test]
    public async Task GetUsableByUserAsync_ExcludesUsedAndCancelledCodes()
    {
        User user = await SaveUserAsync();
        PasswordResetCode usable = await SaveCodeAsync(user.Id, 'c');
        PasswordResetCode used = await SaveCodeAsync(user.Id, 'd');
        PasswordResetCode cancelled = await SaveCodeAsync(user.Id, 'e');

        IdentityDbContext changeContext = NewContext();
        DateTimeOffset now = Time.GetUtcNow();
        (await changeContext.PasswordResetCodes.SingleAsync(c => c.Id == used.Id, CancellationToken.None)).Use(now);
        (await changeContext.PasswordResetCodes.SingleAsync(c => c.Id == cancelled.Id, CancellationToken.None)).Cancel(now);
        await changeContext.SaveChangesAsync(CancellationToken.None);

        IReadOnlyList<PasswordResetCode> codes =
            await new PasswordResetCodeRepository(NewContext()).GetUsableByUserAsync(user.Id, CancellationToken.None);

        Assert.That(codes.Select(c => c.Id), Is.EqualTo(new[] { usable.Id }));
    }

    [Test]
    public async Task CountCreatedSinceAsync_CountsByCreatedDate()
    {
        User user = await SaveUserAsync();
        await SaveCodeAsync(user.Id, 'f');
        Time.Advance(TimeSpan.FromMinutes(40));
        DateTimeOffset windowStart = Time.GetUtcNow();
        await SaveCodeAsync(user.Id, 'g');
        Time.Advance(TimeSpan.FromMinutes(5));
        await SaveCodeAsync(user.Id, 'h');

        int count = await new PasswordResetCodeRepository(NewContext())
            .CountCreatedSinceAsync(user.Id, windowStart, CancellationToken.None);

        Assert.That(count, Is.EqualTo(2), "The code created exactly at the window start counts; the older one doesn't.");
    }

    [Test]
    public async Task CountCreatedSinceAsync_LeavesOutCodesByAHubAdmin_AndOtherPeople()
    {
        User user = await SaveUserAsync();
        await SaveCodeAsync(user.Id, 'j');
        await SaveCodeAsync(user.Id, 'k', requestedByAdmin: true);

        PasswordResetCodeRepository repository = new(NewContext());
        int own = await repository.CountCreatedSinceAsync(user.Id, Time.GetUtcNow(), CancellationToken.None);
        int someoneElse = await repository.CountCreatedSinceAsync(Guid.CreateVersion7(), Time.GetUtcNow(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(own, Is.EqualTo(1));
            Assert.That(someoneElse, Is.Zero);
        });
    }

    [Test]
    public async Task DeletingTheUser_DeletesTheirCodes()
    {
        User user = await SaveUserAsync();
        await SaveCodeAsync(user.Id, 'i');

        await ExecuteAsync($"DELETE FROM identity.\"User\" WHERE \"Id\" = '{user.Id}'", CancellationToken.None);

        Assert.That(await NewContext().PasswordResetCodes.CountAsync(CancellationToken.None), Is.Zero);
    }
}
