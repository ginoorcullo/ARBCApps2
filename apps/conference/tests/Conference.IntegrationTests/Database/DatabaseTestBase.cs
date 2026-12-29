using Conference.Infrastructure.Persistence;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Infrastructure;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Runs each test inside one database transaction that is rolled back afterwards, so every test starts from the
/// migrated, seeded state.
/// </summary>
/// <remarks>
/// An expected failure from raw SQL aborts the PostgreSQL transaction, and every later statement fails.
/// Use <see cref="AssertSqlFailsAsync"/> for those cases; it wraps the statement in a savepoint.
/// EF's SaveChanges sets its own savepoint inside an outer transaction, so it recovers by itself.
/// The transaction is never committed, so a deferred constraint (such as <c>EX_QuestionQueue_Priority_Active</c>) is
/// never checked unless the test calls <see cref="CheckDeferredConstraintsAsync"/>.
/// </remarks>
public abstract class DatabaseTestBase
{
    private readonly List<ConferenceDbContext> _contexts = [];
    private NpgsqlConnection? _connection;
    private NpgsqlTransaction? _transaction;

    /// <summary>The clock used by the audit interceptor, starting at 2026-01-01T00:00:00Z.</summary>
    // Assigned in BeginTransactionAsync, which NUnit runs before every test, so it is never read as null.
    protected FixedTimeProvider Time { get; private set; } = null!;

    /// <summary>The user recorded by the audit interceptor.</summary>
    protected TestCurrentUser CurrentUser { get; } = new(new Guid("0197a0b0-0000-7000-8000-000000000042"));

    private NpgsqlConnection Connection => _connection ?? throw new InvalidOperationException("No open connection.");

    private NpgsqlTransaction Transaction => _transaction ?? throw new InvalidOperationException("No open transaction.");

    /// <summary>Opens the connection and the per-test transaction.</summary>
    [SetUp]
    public async Task BeginTransactionAsync()
    {
        Time = new FixedTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        _connection = new NpgsqlConnection(PostgresFixture.ConnectionString);
        await _connection.OpenAsync(CancellationToken.None);
        _transaction = await _connection.BeginTransactionAsync(CancellationToken.None);
    }

    /// <summary>Rolls back everything the test did.</summary>
    [TearDown]
    public async Task RollbackAsync()
    {
        foreach (ConferenceDbContext context in _contexts)
        {
            await context.DisposeAsync();
        }

        _contexts.Clear();

        if (_transaction is not null)
        {
            await _transaction.RollbackAsync(CancellationToken.None);
            await _transaction.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }

    /// <summary>
    /// Creates a fresh context on the test's connection and transaction, so a test can save in one context and
    /// re-read in another.
    /// </summary>
    /// <returns>A new context; disposed automatically after the test.</returns>
    protected ConferenceDbContext NewContext() => NewContext(CurrentUser);

    /// <summary>Creates a fresh context whose audit values use <paramref name="user"/>.</summary>
    /// <param name="user">The user the audit interceptor records.</param>
    /// <returns>A new context; disposed automatically after the test.</returns>
    protected ConferenceDbContext NewContext(TestCurrentUser user)
    {
        DbContextOptions<ConferenceDbContext> options = new DbContextOptionsBuilder<ConferenceDbContext>()
            .UseNpgsql(Connection)
            .AddInterceptors(new AuditInterceptor(user, Time))
            .Options;

        ConferenceDbContext context = new(options);
        context.Database.UseTransaction(Transaction);
        _contexts.Add(context);
        return context;
    }

    /// <summary>Runs raw SQL that must fail with <paramref name="sqlState"/>, inside a savepoint so the test can continue.</summary>
    /// <param name="sql">The statement to run.</param>
    /// <param name="sqlState">The expected PostgreSQL error code, e.g. <c>23505</c>.</param>
    /// <param name="cancellationToken">Cancels the database calls.</param>
    /// <returns>The PostgreSQL exception that was raised.</returns>
    protected async Task<PostgresException> AssertSqlFailsAsync(string sql, string sqlState, CancellationToken cancellationToken)
    {
        await ExecuteAsync("SAVEPOINT expected_failure", cancellationToken);
        try
        {
            await ExecuteAsync(sql, cancellationToken);
        }
        catch (PostgresException exception)
        {
            await ExecuteAsync("ROLLBACK TO SAVEPOINT expected_failure", cancellationToken);
            Assert.That(exception.SqlState, Is.EqualTo(sqlState), exception.MessageText);
            return exception;
        }

        await ExecuteAsync("RELEASE SAVEPOINT expected_failure", cancellationToken);
        Assert.Fail($"Expected SQL state {sqlState}, but the statement succeeded: {sql}");
        throw new InvalidOperationException("Unreachable.");
    }

    /// <summary>
    /// Checks every pending deferred constraint now, as a commit would. Tests never commit (the transaction is rolled
    /// back), so without this a deferred constraint could be broken and the test would still pass.
    /// </summary>
    /// <param name="cancellationToken">Cancels the database call.</param>
    /// <returns>A task that fails with a <see cref="PostgresException"/> if a deferred constraint is broken.</returns>
    protected Task CheckDeferredConstraintsAsync(CancellationToken cancellationToken) =>
        ExecuteAsync("SET CONSTRAINTS ALL IMMEDIATE", cancellationToken);

    /// <summary>Runs raw SQL on the test's transaction.</summary>
    /// <param name="sql">The statement to run.</param>
    /// <param name="cancellationToken">Cancels the database call.</param>
    /// <returns>The number of rows affected.</returns>
    protected async Task<int> ExecuteAsync(string sql, CancellationToken cancellationToken)
    {
        await using NpgsqlCommand command = new(sql, Connection, Transaction);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Runs a raw SQL query on the test's transaction and returns its first column of the first row.</summary>
    /// <param name="sql">The query to run.</param>
    /// <param name="cancellationToken">Cancels the database call.</param>
    /// <returns>The value, or <see langword="null"/> for no row or SQL <c>NULL</c>.</returns>
    protected async Task<object?> ScalarAsync(string sql, CancellationToken cancellationToken)
    {
        await using NpgsqlCommand command = new(sql, Connection, Transaction);
        object? value = await command.ExecuteScalarAsync(cancellationToken);
        return value is DBNull ? null : value;
    }
}
