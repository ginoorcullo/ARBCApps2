using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// Starts one throwaway PostgreSQL 17 container for every test in this namespace, and applies all migrations once.
/// Tests outside this namespace (pure unit tests) don't trigger it, so they run without Docker.
/// </summary>
[SetUpFixture]
public sealed class PostgresFixture
{
    private static PostgreSqlContainer? _container;

    /// <summary>The running container, for tests that run a program inside it.</summary>
    /// <exception cref="InvalidOperationException">The fixture has not started.</exception>
    public static PostgreSqlContainer Container =>
        _container ?? throw new InvalidOperationException("PostgresFixture has not started.");

    /// <summary>The connection string of the running container.</summary>
    /// <exception cref="InvalidOperationException">The fixture has not started.</exception>
    public static string ConnectionString => Container.GetConnectionString();

    /// <summary>
    /// Creates an empty database in the container, for tests whose changes can't be rolled back. Other tests don't see it.
    /// </summary>
    /// <param name="name">Its name: lowercase letters and <c>_</c>, and used by no other test class.</param>
    /// <returns>Its connection string.</returns>
    public static async Task<string> CreateDatabaseAsync(string name)
    {
        await using NpgsqlConnection connection = new(ConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using NpgsqlCommand command = new($"CREATE DATABASE {name}", connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None);
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString;
    }

    /// <summary>Starts the container and migrates the database.</summary>
    [OneTimeSetUp]
    public async Task StartAsync()
    {
        try
        {
            // Neon sorts text by character code unless a query says otherwise, so "de la Cruz" comes after "Zamora". The
            // image would sort like a dictionary, and hide a query that forgets to say so.
            _container = new PostgreSqlBuilder("postgres:17")
                .WithEnvironment("POSTGRES_INITDB_ARGS", "--locale=C.UTF-8")
                .Build();
            await _container.StartAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            Assert.Fail($"Docker Desktop must be running for the Identity.IntegrationTests.Database tests. ({exception.GetType().Name}: {exception.Message})");
        }

        DbContextOptions<IdentityDbContext> options = new DbContextOptionsBuilder<IdentityDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using IdentityDbContext context = new(options);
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
