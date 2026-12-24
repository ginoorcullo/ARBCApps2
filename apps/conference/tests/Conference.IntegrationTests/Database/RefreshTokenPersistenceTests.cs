using Conference.Domain.Common;
using Conference.Domain.References;
using Conference.Domain.Users;
using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Refresh tokens are stored as unique hashes, are found by hash or session, can't be used twice at once (xmin),
/// and go away with their user (data-model.md).
/// </summary>
public class RefreshTokenPersistenceTests : DatabaseTestBase
{
    private static readonly DateTimeOffset SessionEnd = new(2026, 1, 8, 0, 0, 0, TimeSpan.Zero);

    private async Task<User> SaveUserAsync()
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "ana", AccessId.Host, "hash").Value;
        ConferenceDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    private async Task<RefreshToken> SaveTokenAsync(Guid userId, string hash, Guid? sessionId = null)
    {
        RefreshToken token = RefreshToken.Issue(userId, sessionId ?? Guid.CreateVersion7(), hash, SessionEnd);
        ConferenceDbContext context = NewContext();
        context.RefreshTokens.Add(token);
        await context.SaveChangesAsync(CancellationToken.None);
        return token;
    }

    [Test]
    public async Task SavedToken_RoundTrips()
    {
        User user = await SaveUserAsync();
        RefreshToken saved = await SaveTokenAsync(user.Id, new string('a', 64));

        RefreshToken stored = await NewContext().RefreshTokens.SingleAsync(t => t.Id == saved.Id, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(stored.UserId, Is.EqualTo(user.Id));
            Assert.That(stored.SessionId, Is.EqualTo(saved.SessionId));
            Assert.That(stored.TokenHash, Is.EqualTo(new string('a', 64)));
            Assert.That(stored.ExpiresAt, Is.EqualTo(SessionEnd));
            Assert.That(stored.UsedAt, Is.Null);
        });
    }

    [Test]
    public async Task DuplicateHash_IsRejected()
    {
        User user = await SaveUserAsync();
        await SaveTokenAsync(user.Id, new string('b', 64));

        DbUpdateException exception = Assert.ThrowsAsync<DbUpdateException>(() => SaveTokenAsync(user.Id, new string('b', 64)))!;

        // Assert.ThrowsAsync fails the test when nothing is thrown, so exception is non-null here.
        Assert.That((exception.InnerException as PostgresException)?.SqlState, Is.EqualTo(PostgresErrorCodes.UniqueViolation));
    }

    [Test]
    public async Task GetByHashAsync_FindsTheToken()
    {
        User user = await SaveUserAsync();
        RefreshToken saved = await SaveTokenAsync(user.Id, new string('d', 64));
        RefreshTokenRepository repository = new(NewContext());

        RefreshToken? found = await repository.GetByHashAsync(new string('d', 64), CancellationToken.None);
        RefreshToken? missing = await repository.GetByHashAsync(new string('e', 64), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found?.Id, Is.EqualTo(saved.Id));
            Assert.That(missing, Is.Null);
        });
    }

    [Test]
    public async Task GetActiveBySessionAsync_ReturnsOnlyUnrevokedTokensOfThatSession()
    {
        User user = await SaveUserAsync();
        Guid sessionId = Guid.CreateVersion7();
        RefreshToken active = await SaveTokenAsync(user.Id, new string('f', 64), sessionId);
        RefreshToken revoked = await SaveTokenAsync(user.Id, new string('g', 64), sessionId);
        await SaveTokenAsync(user.Id, new string('h', 64)); // Another session.

        ConferenceDbContext revokeContext = NewContext();
        (await revokeContext.RefreshTokens.SingleAsync(t => t.Id == revoked.Id, CancellationToken.None)).Revoke(SessionEnd.AddDays(-1));
        await revokeContext.SaveChangesAsync(CancellationToken.None);

        IReadOnlyList<RefreshToken> tokens =
            await new RefreshTokenRepository(NewContext()).GetActiveBySessionAsync(sessionId, CancellationToken.None);

        Assert.That(tokens.Select(t => t.Id), Is.EqualTo(new[] { active.Id }));
    }

    [Test]
    public async Task GetActiveByUserAsync_ReturnsOnlyUnusedUnrevokedTokensOfThatUser()
    {
        User user = await SaveUserAsync();
        RefreshToken active = await SaveTokenAsync(user.Id, new string('j', 64));
        RefreshToken used = await SaveTokenAsync(user.Id, new string('k', 64));
        RefreshToken revoked = await SaveTokenAsync(user.Id, new string('l', 64));

        ConferenceDbContext changeContext = NewContext();
        DateTimeOffset now = SessionEnd.AddDays(-1);
        (await changeContext.RefreshTokens.SingleAsync(t => t.Id == used.Id, CancellationToken.None)).Use(now, Guid.CreateVersion7());
        (await changeContext.RefreshTokens.SingleAsync(t => t.Id == revoked.Id, CancellationToken.None)).Revoke(now);
        await changeContext.SaveChangesAsync(CancellationToken.None);

        IReadOnlyList<RefreshToken> tokens =
            await new RefreshTokenRepository(NewContext()).GetActiveByUserAsync(user.Id, CancellationToken.None);

        Assert.That(tokens.Select(t => t.Id), Is.EqualTo(new[] { active.Id }));
    }

    [Test]
    public async Task TwoRequestsUsingTheSameToken_OnlyTheFirstSaveWins()
    {
        User user = await SaveUserAsync();
        RefreshToken saved = await SaveTokenAsync(user.Id, new string('i', 64));
        DateTimeOffset now = SessionEnd.AddDays(-1);

        // Both contexts load the token before either saves, like two refresh requests arriving together.
        ConferenceDbContext first = NewContext();
        ConferenceDbContext second = NewContext();
        RefreshToken firstCopy = await first.RefreshTokens.SingleAsync(t => t.Id == saved.Id, CancellationToken.None);
        RefreshToken secondCopy = await second.RefreshTokens.SingleAsync(t => t.Id == saved.Id, CancellationToken.None);
        firstCopy.Use(now, Guid.CreateVersion7());
        secondCopy.Use(now, Guid.CreateVersion7());

        Result firstSave = await new UnitOfWork(first).SaveChangesAsync(CancellationToken.None);
        Result secondSave = await new UnitOfWork(second).SaveChangesAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(firstSave.IsSuccess, Is.True);
            Assert.That(secondSave.Error, Is.EqualTo(AuthErrors.InvalidRefreshToken));
        });
    }

    [Test]
    public async Task DeletingTheUser_DeletesTheirTokens()
    {
        User user = await SaveUserAsync();
        await SaveTokenAsync(user.Id, new string('c', 64));

        await ExecuteAsync($"DELETE FROM users.\"User\" WHERE \"Id\" = '{user.Id}'", CancellationToken.None);

        Assert.That(await NewContext().RefreshTokens.CountAsync(CancellationToken.None), Is.Zero);
    }
}
