using Identity.Application.Abstractions.Persistence;
using Identity.Application.Auth;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>Projects profiles from a <see cref="FakeUserRepository"/>.</summary>
/// <param name="users">The users to read.</param>
public sealed class FakeAccountQueries(FakeUserRepository users) : IAccountQueries
{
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
}
