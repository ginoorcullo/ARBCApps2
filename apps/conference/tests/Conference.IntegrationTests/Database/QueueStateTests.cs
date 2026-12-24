using Conference.Domain.Common;
using Conference.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// The single queue-state row and the deferrable priority constraint from the AddQueueState migration
/// (data-model.md; research R2, R3).
/// </summary>
public class QueueStateTests : DatabaseTestBase
{
    [Test]
    public async Task AfterMigration_OneSeededRowExists()
    {
        List<QueueState> rows = await NewContext().QueueState.ToListAsync(CancellationToken.None);

        Assert.That(rows, Has.Count.EqualTo(1));
        QueueState state = rows[0];
        Assert.Multiple(() =>
        {
            Assert.That(state.Id, Is.EqualTo(QueueState.SingletonId));
            Assert.That(state.Version, Is.Zero);
            Assert.That(state.IsDisplayLive, Is.False);
            Assert.That(state.CreatedBy, Is.EqualTo(SystemIdentity.Id));
        });
    }

    [Test]
    public async Task SecondRow_IsRejected() =>
        await AssertSqlFailsAsync(
            """
            INSERT INTO question."QueueState" ("Id", "Version", "IsDisplayLive", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate")
            VALUES (2, 0, false, '00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now())
            """,
            "23514",
            CancellationToken.None);

    [Test]
    public async Task NegativeVersion_IsRejected() =>
        await AssertSqlFailsAsync("""UPDATE question."QueueState" SET "Version" = -1""", "23514", CancellationToken.None);

    [Test]
    public async Task PriorityConstraint_IsDeferrableAndInitiallyDeferred()
    {
        await using NpgsqlConnection connection = new(PostgresFixture.ConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using NpgsqlCommand command = new(
            """SELECT condeferrable, condeferred FROM pg_constraint WHERE conname = 'EX_QuestionQueue_Priority_Active'""",
            connection);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(CancellationToken.None);

        Assert.That(await reader.ReadAsync(CancellationToken.None), Is.True, "The exclusion constraint is missing.");
        Assert.Multiple(() =>
        {
            Assert.That(reader.GetBoolean(0), Is.True, "deferrable");
            Assert.That(reader.GetBoolean(1), Is.True, "initially deferred");
        });
    }

    [Test]
    public async Task OldUniquePriorityIndex_IsGone()
    {
        await using NpgsqlConnection connection = new(PostgresFixture.ConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using NpgsqlCommand command = new(
            """SELECT count(*) FROM pg_indexes WHERE indexname = 'IX_QuestionQueue_Priority_Active'""",
            connection);

        long count = (long)(await command.ExecuteScalarAsync(CancellationToken.None) ?? 0L);

        Assert.That(count, Is.Zero);
    }
}
