using Identity.Application.Apps;
using Identity.Application.Apps.ListApps;
using Identity.UnitTests.Application.Fakes;
using Shared.Domain;

namespace Identity.UnitTests.Application.Apps;

/// <summary>The list shows which roles can be given, the hub's own one included.</summary>
public class ListAppsQueryHandlerTests
{
    [Test]
    public async Task ReturnsEveryApp_WithItsRoles()
    {
        AuthTestContext context = new();

        Result<IReadOnlyList<AppDto>> result =
            await new ListAppsQueryHandler(context.AppQueries).Handle(new ListAppsQuery(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value.Select(app => app.Code), Is.EquivalentTo(new[] { "hub", "conference" }));
            Assert.That(
                result.Value.Single(app => app.Code == "conference").Roles,
                Does.Contain(new AppRoleDto("CoHost", "Co-Host")));
        });
    }
}
