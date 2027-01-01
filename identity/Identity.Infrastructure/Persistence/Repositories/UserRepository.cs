using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core <see cref="IUserRepository"/>. Every user is loaded with their sign-in details and roles, because a role that
/// wasn't loaded looks like no role. The email and username columns ignore letter case (collation).
/// </summary>
/// <param name="context">The database context.</param>
public sealed class UserRepository(IdentityDbContext context) : IUserRepository
{
    /// <inheritdoc />
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        CompleteUsers.SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken) =>
        // One account's email could equal another's username; the email match wins, so the result is predictable.
        CompleteUsers
            .Where(u => u.Email == login || u.Username == login)
            .OrderBy(u => u.Email == login ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        CompleteUsers.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

    /// <inheritdoc />
    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        CompleteUsers.SingleOrDefaultAsync(u => u.Username == username, cancellationToken);

    /// <inheritdoc />
    public Task<bool> AnyHubAdminAsync(CancellationToken cancellationToken) =>
        context.UserAppRoles.AnyAsync(r => r.AppCode == App.HubCode && r.RoleName == AppRole.HubAdmin, cancellationToken);

    /// <inheritdoc />
    public Task<int> CountOtherActiveHubAdminsAsync(Guid userId, CancellationToken cancellationToken) =>
        context.Users.CountAsync(
            u => u.Id != userId && u.IsActive && u.Roles.Any(r => r.AppCode == App.HubCode && r.RoleName == AppRole.HubAdmin),
            cancellationToken);

    /// <inheritdoc />
    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(u => u.Email == email, cancellationToken);

    /// <inheritdoc />
    public Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(u => u.Username == username, cancellationToken);

    /// <inheritdoc />
    public void Add(User user) => context.Users.Add(user);

    private IQueryable<User> CompleteUsers => context.Users.Include(u => u.Details).Include(u => u.Roles);
}
