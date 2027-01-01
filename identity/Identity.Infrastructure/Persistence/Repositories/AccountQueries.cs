using Identity.Application.Abstractions.Persistence;
using Identity.Application.Accounts;
using Identity.Application.Auth;
using Identity.Application.People;
using Identity.Domain.Accounts;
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

        return row is null
            ? null
            : new UserProfileDto(row.Id, row.FirstName, row.LastName, row.Email, row.Username, ByApp(row.Roles));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountDto>> ListAccountsAsync(CancellationToken cancellationToken)
    {
        List<AccountRow> rows = await ByName(context.Users.AsNoTracking())
            .Select(u => new AccountRow(
                u.Id,
                u.FirstName,
                u.LastName,
                u.Email,
                u.Username,
                u.IsActive,
                u.Roles.Select(r => new RoleRow(r.AppCode, r.RoleName)).ToList()))
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new AccountDto(
                row.Id, row.FirstName, row.LastName, row.Email, row.Username, ByApp(row.Roles), row.IsActive))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PersonDto>> ListPeopleAsync(string appCode, string roleName, CancellationToken cancellationToken) =>
        await ByName(context.Users
                .AsNoTracking()
                .Where(u => u.IsActive && u.Roles.Any(r => r.AppCode == appCode && r.RoleName == roleName)))
            .Select(u => new PersonDto(u.Id, u.FirstName, u.LastName))
            .ToListAsync(cancellationToken);

    // Without a collation, the order depends on how the database was created. Neon's default sorts "de la Cruz" after
    // "Zamora", because it puts every capital letter first. The ID makes the order of two people with one name stable.
    private static IOrderedQueryable<User> ByName(IQueryable<User> users) =>
        users
            .OrderBy(u => EF.Functions.Collate(u.LastName, Collations.CaseInsensitive))
            .ThenBy(u => EF.Functions.Collate(u.FirstName, Collations.CaseInsensitive))
            .ThenBy(u => u.Id);

    // Built in memory, because EF can't translate ToDictionary to SQL.
    private static Dictionary<string, string> ByApp(List<RoleRow> roles) =>
        roles.ToDictionary(role => role.AppCode, role => role.RoleName);

    private sealed record ProfileRow(
        Guid Id,
        string FirstName,
        string LastName,
        string Email,
        string Username,
        List<RoleRow> Roles);

    private sealed record AccountRow(
        Guid Id,
        string FirstName,
        string LastName,
        string Email,
        string Username,
        bool IsActive,
        List<RoleRow> Roles);

    private sealed record RoleRow(string AppCode, string RoleName);
}
