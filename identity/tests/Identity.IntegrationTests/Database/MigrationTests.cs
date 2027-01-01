using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Database;

/// <summary>
/// Setup is repeatable, the migrations match the model, and everything is in one schema.
/// Deliberately not a <see cref="DatabaseTestBase"/>: EF Core 9+ refuses to migrate inside an open transaction.
/// </summary>
public class MigrationTests
{
    private static IdentityDbContext NewContext() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql(PostgresFixture.ConnectionString).Options);

    [Test]
    public async Task AfterSetup_NoMigrationsArePending()
    {
        await using IdentityDbContext context = NewContext();

        IEnumerable<string> pending = await context.Database.GetPendingMigrationsAsync(CancellationToken.None);

        Assert.That(pending, Is.Empty);
    }

    [Test]
    public async Task MigratingAgain_ChangesNothing()
    {
        await using IdentityDbContext context = NewContext();
        int appsBefore = await context.Apps.CountAsync(CancellationToken.None);
        int rolesBefore = await context.AppRoles.CountAsync(CancellationToken.None);

        await context.Database.MigrateAsync(CancellationToken.None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await context.Apps.CountAsync(CancellationToken.None), Is.EqualTo(appsBefore));
            Assert.That(await context.AppRoles.CountAsync(CancellationToken.None), Is.EqualTo(rolesBefore));
        });
    }

    [Test]
    public async Task EveryTable_IsInTheSchemaIdentity_WithTheAuditColumns()
    {
        await using IdentityDbContext context = NewContext();

        // EF Core's own list of applied migrations is the one exception.
        List<string> tables = await context.Database
            .SqlQuery<string>($"""
                SELECT table_schema || '.' || table_name AS "Value" FROM information_schema.tables
                WHERE table_schema NOT IN ('pg_catalog', 'information_schema') AND table_name <> '__EFMigrationsHistory'
                """)
            .ToListAsync(CancellationToken.None);
        List<string> audited = await context.Database
            .SqlQuery<string>($"""
                SELECT table_schema || '.' || table_name AS "Value" FROM information_schema.columns
                WHERE column_name IN ('CreatedBy', 'CreatedDate', 'UpdatedBy', 'UpdatedDate') AND is_nullable = 'NO'
                GROUP BY table_schema, table_name HAVING count(*) = 4
                """)
            .ToListAsync(CancellationToken.None);

        string[] expected =
        [
            "identity.App", "identity.AppRole", "identity.User", "identity.UserDetails", "identity.UserAppRole",
            "identity.RefreshToken", "identity.PasswordResetCode",
        ];
        Assert.Multiple(() =>
        {
            Assert.That(tables, Is.EquivalentTo(expected));
            Assert.That(audited, Is.EquivalentTo(expected));
        });
    }

    [Test]
    public void Model_HasNoChangesMissingFromMigrations()
    {
        using IdentityDbContext context = NewContext();

        Assert.That(context.Database.HasPendingModelChanges(), Is.False, "Run `dotnet ef migrations add` for the model change.");
    }
}
