using Conference.Domain.Common;
using Conference.Domain.References;
using Microsoft.EntityFrameworkCore;

namespace Conference.IntegrationTests.Database;

/// <summary>User Story 2: the reference lists exist after setup, with fixed ids.</summary>
public class ReferenceDataTests : DatabaseTestBase
{
    private static readonly DateTime SeedDate = new(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task AccessLevels_AreExactlyTheSeedRows()
    {
        List<(int Id, string Description)> rows = (await NewContext().Access
                .OrderBy(a => a.Id)
                .Select(a => new { a.Id, a.Description })
                .ToListAsync(CancellationToken.None))
            .Select(a => ((int)a.Id, a.Description))
            .ToList();

        Assert.That(rows, Is.EqualTo(new[] { (1, "Admin"), (2, "Host"), (3, "Guest"), (4, "Co-Host"), (5, "Speaker") }));
    }

    [Test]
    public async Task QuestionStatuses_AreExactlyTheSeedRows()
    {
        List<(int Id, string Description)> rows = (await NewContext().QuestionStatuses
                .OrderBy(s => s.Id)
                .Select(s => new { s.Id, s.Description })
                .ToListAsync(CancellationToken.None))
            .Select(s => ((int)s.Id, s.Description))
            .ToList();

        Assert.That(rows, Is.EqualTo(new[] { (1, "Waiting"), (2, "In Queue"), (3, "Done"), (4, "Rejected") }));
    }

    [Test]
    public async Task SeedRows_HaveSystemAuditValuesInUtc()
    {
        List<Access> access = await NewContext().Access.ToListAsync(CancellationToken.None);
        List<QuestionStatus> statuses = await NewContext().QuestionStatuses.ToListAsync(CancellationToken.None);
        IEnumerable<AuditableEntity> rows = access.Cast<AuditableEntity>().Concat(statuses);

        foreach (AuditableEntity row in rows)
        {
            Assert.Multiple(() =>
            {
                Assert.That(row.CreatedBy, Is.EqualTo(SystemIdentity.Id));
                Assert.That(row.UpdatedBy, Is.EqualTo(SystemIdentity.Id));
                Assert.That(row.CreatedDate, Is.EqualTo(SeedDate));
                Assert.That(row.UpdatedDate, Is.EqualTo(SeedDate));
                Assert.That(row.CreatedDate.Kind, Is.EqualTo(DateTimeKind.Utc));
            });
        }
    }

    [Test]
    public async Task Descriptions_AreUnique()
    {
        const string audit = "'00000000-0000-0000-0000-000000000001', now(), '00000000-0000-0000-0000-000000000001', now()";

        await AssertSqlFailsAsync(
            $"""INSERT INTO "reference"."Access" ("Id", "Description", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES (9, 'Admin', {audit})""",
            "23505",
            CancellationToken.None);

        await AssertSqlFailsAsync(
            $"""INSERT INTO "reference"."QuestionStatus" ("Id", "Description", "CreatedBy", "CreatedDate", "UpdatedBy", "UpdatedDate") VALUES (9, 'Done', {audit})""",
            "23505",
            CancellationToken.None);
    }
}
