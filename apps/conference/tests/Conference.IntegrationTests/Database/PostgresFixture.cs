using Conference.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Starts one throwaway PostgreSQL 17 container for every test in this namespace, and applies all migrations once.
/// Tests outside this namespace (pure unit tests) don't trigger it, so they run without Docker.
/// </summary>
[SetUpFixture]
public sealed class PostgresFixture
{
    private static PostgreSqlContainer? _container;

    /// <summary>The connection string of the running container.</summary>
    /// <exception cref="InvalidOperationException">The fixture has not started.</exception>
    public static string ConnectionString =>
        _container?.GetConnectionString() ?? throw new InvalidOperationException("PostgresFixture has not started.");

    /// <summary>Starts the container and migrates the database.</summary>
    [OneTimeSetUp]
    public async Task StartAsync()
    {
        try
        {
            _container = new PostgreSqlBuilder("postgres:17").Build();
            await _container.StartAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            Assert.Fail($"Docker Desktop must be running for the Conference.IntegrationTests.Database tests. ({exception.GetType().Name}: {exception.Message})");
        }

        DbContextOptions<ConferenceDbContext> options = new DbContextOptionsBuilder<ConferenceDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using ConferenceDbContext context = new(options);
        await context.Database.MigrateAsync(CancellationToken.None);
    }

    /// <summary>Stops and removes the container.</summary>
    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
