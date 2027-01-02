using Conference.Infrastructure.Persistence;
using Conference.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>
/// Setup is repeatable and the migrations match the model (FR-003, SC-002).
/// Deliberately not a <see cref="DatabaseTestBase"/>: EF Core 9+ refuses to migrate inside an open transaction.
/// </summary>
public class MigrationTests
{
    private static ConferenceDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ConferenceDbContext>().UseNpgsql(PostgresFixture.ConnectionString).Options);

    [Test]
    public async Task AfterSetup_NoMigrationsArePending()
    {
        await using ConferenceDbContext context = NewContext();

        IEnumerable<string> pending = await context.Database.GetPendingMigrationsAsync(CancellationToken.None);

        Assert.That(pending, Is.Empty);
    }

    [Test]
    public async Task MigratingAgain_ChangesNothing()
    {
        await using ConferenceDbContext context = NewContext();
        int statusesBefore = await context.QuestionStatuses.CountAsync(CancellationToken.None);

        await context.Database.MigrateAsync(CancellationToken.None);

        Assert.That(await context.QuestionStatuses.CountAsync(CancellationToken.None), Is.EqualTo(statusesBefore));
    }

    [Test]
    public void Model_HasNoChangesMissingFromMigrations()
    {
        using ConferenceDbContext context = NewContext();

        Assert.That(context.Database.HasPendingModelChanges(), Is.False, "Run `dotnet ef migrations add` for the model change.");
    }

    /// <summary>EF Core generated five dropped tables here. They were taken out by hand and must not come back (FR-033).</summary>
    [Test]
    public void StopUsingUserTables_HasNoOperations()
    {
        StopUsingUserTables migration = new();

        Assert.Multiple(() =>
        {
            Assert.That(migration.UpOperations, Is.Empty);
            Assert.That(migration.DownOperations, Is.Empty);
        });
    }

    /// <summary>The old service keeps signing people in with these tables until cutover (FR-033).</summary>
    [TestCase("users", "User")]
    [TestCase("users", "UserDetails")]
    [TestCase("users", "RefreshToken")]
    [TestCase("users", "PasswordResetCode")]
    [TestCase("reference", "Access")]
    public async Task AfterAllMigrations_TheOldSignInTablesStillExist(string schema, string table)
    {
        await using ConferenceDbContext context = NewContext();

        int found = await context.Database
            .SqlQuery<int>($"""SELECT COUNT(*)::int AS "Value" FROM information_schema.tables WHERE table_schema = {schema} AND table_name = {table}""")
            .SingleAsync(CancellationToken.None);

        Assert.That(found, Is.EqualTo(1));
    }
}
