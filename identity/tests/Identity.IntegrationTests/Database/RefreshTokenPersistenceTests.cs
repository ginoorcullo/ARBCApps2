using Identity.Domain.Accounts;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Domain;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// Refresh tokens are stored as unique hashes, are found by hash or session, can't be used twice at once (xmin),
/// are cleaned up once their session has ended, and go away with their user.
/// </summary>
public class RefreshTokenPersistenceTests : DatabaseTestBase
{
    private static readonly DateTimeOffset SessionEnd = new(2026, 1, 8, 0, 0, 0, TimeSpan.Zero);
    private CapturingLogger<RefreshTokenRepository> _log = null!; // Assigned in SetUp before every test.

    [SetUp]
    public void SetUp() => _log = new CapturingLogger<RefreshTokenRepository>();

    private async Task<User> SaveUserAsync()
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "ana", "hash").Value;
        IdentityDbContext context = NewContext();
        context.Users.Add(user);
        await context.SaveChangesAsync(CancellationToken.None);
        return user;
    }

    private RefreshTokenRepository NewRepository() => new(NewContext(), _log);

    private async Task<RefreshToken> SaveTokenAsync(
        Guid userId,
        string hash,
        Guid? sessionId = null,
        DateTimeOffset? expiresAt = null)
    {
        RefreshToken token = RefreshToken.Issue(userId, sessionId ?? Guid.CreateVersion7(), hash, expiresAt ?? SessionEnd);
        IdentityDbContext context = NewContext();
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
        RefreshTokenRepository repository = NewRepository();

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

        IdentityDbContext revokeContext = NewContext();
        (await revokeContext.RefreshTokens.SingleAsync(t => t.Id == revoked.Id, CancellationToken.None)).Revoke(SessionEnd.AddDays(-1));
        await revokeContext.SaveChangesAsync(CancellationToken.None);

        IReadOnlyList<RefreshToken> tokens =
            await NewRepository().GetActiveBySessionAsync(sessionId, CancellationToken.None);

        Assert.That(tokens.Select(t => t.Id), Is.EqualTo(new[] { active.Id }));
    }

    [Test]
    public async Task GetActiveByUserAsync_ReturnsOnlyUnusedUnrevokedTokensOfThatUser()
    {
        User user = await SaveUserAsync();
        RefreshToken active = await SaveTokenAsync(user.Id, new string('j', 64));
        RefreshToken used = await SaveTokenAsync(user.Id, new string('k', 64));
        RefreshToken revoked = await SaveTokenAsync(user.Id, new string('l', 64));

        IdentityDbContext changeContext = NewContext();
        DateTimeOffset now = SessionEnd.AddDays(-1);
        (await changeContext.RefreshTokens.SingleAsync(t => t.Id == used.Id, CancellationToken.None)).Use(now, Guid.CreateVersion7());
        (await changeContext.RefreshTokens.SingleAsync(t => t.Id == revoked.Id, CancellationToken.None)).Revoke(now);
        await changeContext.SaveChangesAsync(CancellationToken.None);

        IReadOnlyList<RefreshToken> tokens =
            await NewRepository().GetActiveByUserAsync(user.Id, CancellationToken.None);

        Assert.That(tokens.Select(t => t.Id), Is.EqualTo(new[] { active.Id }));
    }

    [Test]
    public async Task TwoRequestsUsingTheSameToken_OnlyTheFirstSaveWins()
    {
        User user = await SaveUserAsync();
        RefreshToken saved = await SaveTokenAsync(user.Id, new string('i', 64));
        DateTimeOffset now = SessionEnd.AddDays(-1);

        // Both contexts load the token before either saves, like two refresh requests arriving together.
        IdentityDbContext first = NewContext();
        IdentityDbContext second = NewContext();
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
    public async Task RemoveExpiredAsync_DeletesOnlyTokensOfEndedSessions()
    {
        User user = await SaveUserAsync();
        await SaveTokenAsync(user.Id, new string('m', 64), expiresAt: SessionEnd.AddSeconds(-1));
        await SaveTokenAsync(user.Id, new string('n', 64), expiresAt: SessionEnd);
        RefreshToken valid = await SaveTokenAsync(user.Id, new string('o', 64), expiresAt: SessionEnd.AddSeconds(1));
        RefreshToken used = await SaveTokenAsync(user.Id, new string('p', 64), expiresAt: SessionEnd.AddDays(1));
        RefreshToken revoked = await SaveTokenAsync(user.Id, new string('q', 64), expiresAt: SessionEnd.AddDays(1));
        IdentityDbContext changeContext = NewContext();
        (await changeContext.RefreshTokens.SingleAsync(t => t.Id == used.Id, CancellationToken.None)).Use(SessionEnd, Guid.CreateVersion7());
        (await changeContext.RefreshTokens.SingleAsync(t => t.Id == revoked.Id, CancellationToken.None)).Revoke(SessionEnd);
        await changeContext.SaveChangesAsync(CancellationToken.None);

        await NewRepository().RemoveExpiredAsync(SessionEnd, CancellationToken.None);

        // The used one must stay: presenting it again still has to end its session.
        List<Guid> left = await NewContext().RefreshTokens.Select(t => t.Id).ToListAsync(CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(left, Is.EquivalentTo(new[] { valid.Id, used.Id, revoked.Id }));
            Assert.That(_log.Entries, Is.Empty);
        });
    }

    [Test]
    public async Task DeletingTheUser_DeletesTheirTokens()
    {
        User user = await SaveUserAsync();
        await SaveTokenAsync(user.Id, new string('c', 64));

        await ExecuteAsync($"DELETE FROM identity.\"User\" WHERE \"Id\" = '{user.Id}'", CancellationToken.None);

        Assert.That(await NewContext().RefreshTokens.CountAsync(CancellationToken.None), Is.Zero);
    }
}
