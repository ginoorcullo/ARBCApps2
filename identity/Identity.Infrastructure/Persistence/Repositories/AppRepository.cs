using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IAppRepository"/>.</summary>
/// <param name="context">The database context.</param>
public sealed class AppRepository(IdentityDbContext context) : IAppRepository
{
    /// <inheritdoc />
    public Task<App?> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        context.Apps.Include(a => a.Roles).SingleOrDefaultAsync(a => a.Code == code, cancellationToken);
}
