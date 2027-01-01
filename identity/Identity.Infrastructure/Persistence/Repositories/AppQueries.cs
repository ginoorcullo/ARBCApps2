using Identity.Application.Abstractions.Persistence;
using Identity.Application.Apps;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>Read-only queries about the hub's apps, projected straight to DTOs.</summary>
/// <param name="context">The database context.</param>
public sealed class AppQueries(IdentityDbContext context) : IAppQueries
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<AppDto>> ListAppsAsync(CancellationToken cancellationToken) =>
        await context.Apps
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .Select(a => new AppDto(
                a.Code,
                a.Name,
                a.Roles.OrderBy(r => r.Name).Select(r => new AppRoleDto(r.Name, r.DisplayName)).ToList()))
            .ToListAsync(cancellationToken);
}
