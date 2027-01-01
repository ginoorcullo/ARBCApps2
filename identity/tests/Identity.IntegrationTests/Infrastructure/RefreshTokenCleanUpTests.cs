using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Identity.IntegrationTests.Infrastructure;

/// <summary>A clean-up that fails must not spoil the sign-in that started it. No database needed: there is none.</summary>
public class RefreshTokenCleanUpTests
{
    private const string NoDatabase = "Host=localhost;Port=1;Database=x;Username=x;Password=not-shown;Timeout=2";

    [Test]
    public async Task RemoveExpiredAsync_WithoutADatabase_OnlyWritesAWarning()
    {
        CapturingLogger<RefreshTokenRepository> log = new();
        await using IdentityDbContext context =
            new(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(NoDatabase).Options);

        await new RefreshTokenRepository(context, log).RemoveExpiredAsync(DateTimeOffset.UtcNow, CancellationToken.None);

        CapturedLogEntry entry = log.Entries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(entry.Message, Does.StartWith("Removing expired refresh tokens failed"));
            Assert.That(entry.Message, Does.Not.Contain("not-shown"));
        });
    }

    [Test]
    public async Task RemoveExpiredAsync_WhenTheRequestIsCancelled_DoesntThrowEither()
    {
        CapturingLogger<RefreshTokenRepository> log = new();
        await using IdentityDbContext context =
            new(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(NoDatabase).Options);

        await new RefreshTokenRepository(context, log).RemoveExpiredAsync(DateTimeOffset.UtcNow, new CancellationToken(canceled: true));

        Assert.That(log.Entries, Has.Count.EqualTo(1));
    }
}
