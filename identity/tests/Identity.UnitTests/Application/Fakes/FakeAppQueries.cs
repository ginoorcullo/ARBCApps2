using Identity.Application.Abstractions.Persistence;
using Identity.Application.Apps;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>Projects the apps of a <see cref="FakeAppRepository"/>.</summary>
/// <param name="apps">The apps to read.</param>
public sealed class FakeAppQueries(FakeAppRepository apps) : IAppQueries
{
    /// <inheritdoc />
    public Task<IReadOnlyList<AppDto>> ListAppsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AppDto>>(apps.Apps
            .OrderBy(app => app.Name, StringComparer.Ordinal)
            .Select(app => new AppDto(
                app.Code,
                app.Name,
                app.Roles
                    .OrderBy(role => role.Name, StringComparer.Ordinal)
                    .Select(role => new AppRoleDto(role.Name, role.DisplayName))
                    .ToList()))
            .ToList());
}
