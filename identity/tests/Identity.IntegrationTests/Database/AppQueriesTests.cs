using Identity.Application.Apps;
using Identity.Infrastructure.Persistence.Repositories;

namespace Identity.IntegrationTests.Database;

/// <summary>The list of apps has the rows that the migrations added, sorted by name.</summary>
public class AppQueriesTests : DatabaseTestBase
{
    [Test]
    public async Task ListAppsAsync_HasEveryAppWithItsRoles_SortedByName()
    {
        IReadOnlyList<AppDto> apps = await new AppQueries(NewContext()).ListAppsAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(apps.Select(app => app.Code), Is.EquivalentTo(new[] { "conference", "hub" }));
            Assert.That(apps.Select(app => app.Name), Is.Ordered);
            Assert.That(
                apps.Single(app => app.Code == "conference").Roles.Select(role => role.Name),
                Is.EqualTo(new[] { "Admin", "CoHost", "Host", "Speaker" }));
            Assert.That(apps.Single(app => app.Code == "hub").Roles.Select(role => role.Name), Is.EqualTo(new[] { "Admin" }));
        });
    }
}
