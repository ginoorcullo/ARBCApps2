using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using Shared.Infrastructure;

namespace Shared.UnitTests.Infrastructure;

/// <summary>A context set up like an API's tries again after a temporary failure. Never connects.</summary>
public class DatabaseRetryExtensionsTests
{
    [Test]
    public void EnableNeonRetry_GivesTheContextARetryingStrategy()
    {
        DbContextOptions options = new DbContextOptionsBuilder()
            .UseNpgsql("Host=localhost", npgsql => npgsql.EnableNeonRetry())
            .Options;
        using DbContext context = new(options);

        IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();

        Assert.Multiple(() =>
        {
            Assert.That(strategy, Is.InstanceOf<NpgsqlRetryingExecutionStrategy>());
            Assert.That(strategy.RetriesOnFailure, Is.True);
        });
    }
}
