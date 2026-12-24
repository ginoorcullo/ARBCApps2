using Conference.Infrastructure.Persistence;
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
        int accessBefore = await context.Access.CountAsync(CancellationToken.None);
        int statusesBefore = await context.QuestionStatuses.CountAsync(CancellationToken.None);

        await context.Database.MigrateAsync(CancellationToken.None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await context.Access.CountAsync(CancellationToken.None), Is.EqualTo(accessBefore));
            Assert.That(await context.QuestionStatuses.CountAsync(CancellationToken.None), Is.EqualTo(statusesBefore));
        });
    }

    [Test]
    public void Model_HasNoChangesMissingFromMigrations()
    {
        using ConferenceDbContext context = NewContext();

        Assert.That(context.Database.HasPendingModelChanges(), Is.False, "Run `dotnet ef migrations add` for the model change.");
    }
}
