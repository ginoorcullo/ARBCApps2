using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>In-memory users. Email and username lookups ignore letter case, like the database collation.</summary>
public sealed class FakeUserRepository : IUserRepository
{
    /// <summary>The stored users (added ones included).</summary>
    public List<User> Users { get; } = [];

    /// <inheritdoc />
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Users.SingleOrDefault(user => user.Id == id));

    /// <inheritdoc />
    public Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken) =>
        Task.FromResult(Users.FirstOrDefault(user =>
            string.Equals(user.Email, login, StringComparison.OrdinalIgnoreCase)
            || string.Equals(user.Username, login, StringComparison.OrdinalIgnoreCase)));

    /// <inheritdoc />
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)));

    /// <inheritdoc />
    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        Task.FromResult(Users.SingleOrDefault(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)));

    /// <inheritdoc />
    public Task<bool> AnyHubAdminAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Users.Any(user => user.IsHubAdmin));

    /// <inheritdoc />
    public Task<int> CountOtherActiveHubAdminsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Users.Count(user => user.Id != userId && user.IsActive && user.IsHubAdmin));

    /// <inheritdoc />
    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(Users.Any(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)));

    /// <inheritdoc />
    public Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken) =>
        Task.FromResult(Users.Any(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)));

    /// <inheritdoc />
    public void Add(User user) => Users.Add(user);
}
