using Identity.Domain.Apps;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Identity.IntegrationTests.Database;

/// <summary>An app is read with its roles, and its version stops two changes at the same moment.</summary>
public class AppRepositoryTests : DatabaseTestBase
{
    [Test]
    public async Task GetByCodeAsync_IncludesTheRoles()
    {
        App? app = await new AppRepository(NewContext()).GetByCodeAsync("conference", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(app?.Name, Is.EqualTo("Conference Ask Us"));
            Assert.That(app?.Roles.Select(role => role.Name), Is.EquivalentTo(new[] { "Admin", "Host", "CoHost", "Speaker" }));
        });
    }

    [Test]
    public async Task GetByCodeAsync_UnknownCode_ReturnsNull() =>
        Assert.That(await new AppRepository(NewContext()).GetByCodeAsync("hymns", CancellationToken.None), Is.Null);

    [Test]
    public async Task VersionRaisedByTwoContexts_OnlyTheFirstSaveWins()
    {
        // Both load the app before either saves, like two hub admins removing each other at the same moment.
        IdentityDbContext first = NewContext();
        IdentityDbContext second = NewContext();
        (await first.Apps.SingleAsync(app => app.Code == App.HubCode, CancellationToken.None)).RaiseVersion();
        (await second.Apps.SingleAsync(app => app.Code == App.HubCode, CancellationToken.None)).RaiseVersion();

        await first.SaveChangesAsync(CancellationToken.None);

        Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(CancellationToken.None));
    }
}
