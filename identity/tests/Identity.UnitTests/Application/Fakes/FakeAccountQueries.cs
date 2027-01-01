using Identity.Application.Abstractions.Persistence;
using Identity.Application.Accounts;
using Identity.Application.Auth;
using Identity.Application.People;
using Identity.Domain.Accounts;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>Projects profiles, accounts and people from a <see cref="FakeUserRepository"/>.</summary>
/// <param name="users">The users to read.</param>
public sealed class FakeAccountQueries(FakeUserRepository users) : IAccountQueries
{
    private IEnumerable<User> ByName => users.Users
        .OrderBy(user => user.LastName, StringComparer.OrdinalIgnoreCase)
        .ThenBy(user => user.FirstName, StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(users.Users
            .Where(user => user.Id == userId)
            .Select(user => new UserProfileDto(
                user.Id,
                user.FirstName,
                user.LastName,
                user.Email,
                user.Username,
                user.Roles.ToDictionary(role => role.AppCode, role => role.RoleName)))
            .SingleOrDefault());

    /// <inheritdoc />
    public Task<IReadOnlyList<AccountDto>> ListAccountsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<AccountDto>>(ByName.Select(AccountDto.From).ToList());

    /// <inheritdoc />
    public Task<IReadOnlyList<PersonDto>> ListPeopleAsync(string appCode, string roleName, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<PersonDto>>(ByName
            .Where(user => user.IsActive && user.RoleIn(appCode) == roleName)
            .Select(user => new PersonDto(user.Id, user.FirstName, user.LastName))
            .ToList());
}
