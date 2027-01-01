using Identity.Application.Abstractions.Persistence;
using Identity.Application.Auth;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>Read-only account queries, projected straight to DTOs (no tracking, no password column read).</summary>
/// <param name="context">The database context.</param>
public sealed class AccountQueries(IdentityDbContext context) : IAccountQueries
{
    /// <inheritdoc />
    public async Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        ProfileRow? row = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new ProfileRow(
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                u.Username,
                u.Roles.Select(r => new RoleRow(r.AppCode, r.RoleName)).ToList()))
            .SingleOrDefaultAsync(cancellationToken);

        // The dictionary is built in memory, because EF can't translate ToDictionary to SQL.
        return row is null
            ? null
            : new UserProfileDto(
                row.Id,
                row.FirstName,
                row.LastName,
                row.Email,
                row.Username,
                row.Roles.ToDictionary(role => role.AppCode, role => role.RoleName));
    }

    private sealed record ProfileRow(
        Guid Id,
        string FirstName,
        string LastName,
        string Email,
        string Username,
        List<RoleRow> Roles);

    private sealed record RoleRow(string AppCode, string RoleName);
}
