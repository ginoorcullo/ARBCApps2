using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;
using Shared.Domain;

namespace Identity.IntegrationTests.Database;

/// <summary>The migrations add exactly these apps and roles. A role that's missing here can't be given to anyone.</summary>
public class SeedRowsTests : DatabaseTestBase
{
    private static readonly DateTime SeedDate = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Test]
    public async Task Apps_AreExactlyTheSeedRows()
    {
        List<(string Code, string Name, int Version)> rows = (await NewContext().Apps.ToListAsync(CancellationToken.None))
            .Select(app => (app.Code, app.Name, app.Version))
            .ToList();

        Assert.That(rows, Is.EquivalentTo(new[] { ("hub", "ARBC Apps Hub", 0), ("conference", "Conference Ask Us", 0) }));
    }

    [Test]
    public async Task Roles_AreExactlyTheSeedRows()
    {
        List<(string AppCode, string Name, string DisplayName)> rows =
            (await NewContext().AppRoles.ToListAsync(CancellationToken.None))
            .Select(role => (role.AppCode, role.Name, role.DisplayName))
            .ToList();

        Assert.That(rows, Is.EquivalentTo(new[]
        {
            ("hub", "Admin", "Admin"),
            ("conference", "Admin", "Admin"),
            ("conference", "Host", "Host"),
            ("conference", "CoHost", "Co-Host"),
            ("conference", "Speaker", "Speaker"),
        }));
    }

    [Test]
    public async Task SeedRows_HaveSystemAuditValuesInUtc()
    {
        List<App> apps = await NewContext().Apps.ToListAsync(CancellationToken.None);
        List<AppRole> roles = await NewContext().AppRoles.ToListAsync(CancellationToken.None);
        IEnumerable<AuditableEntity> rows = apps.Cast<AuditableEntity>().Concat(roles);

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
}
