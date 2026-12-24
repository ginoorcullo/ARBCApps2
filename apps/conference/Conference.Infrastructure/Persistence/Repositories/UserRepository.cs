using Conference.Application.Abstractions.Persistence;
using Conference.Domain.References;
using Conference.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Conference.Infrastructure.Persistence.Repositories;

/// <summary>EF Core <see cref="IUserRepository"/>. The email and username columns ignore letter case (collation).</summary>
/// <param name="context">The database context.</param>
public sealed class UserRepository(ConferenceDbContext context) : IUserRepository
{
    /// <inheritdoc />
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Users.Include(u => u.Details).SingleOrDefaultAsync(u => u.Id == id, cancellationToken);

    /// <inheritdoc />
    public Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken) =>
        // One account's email could equal another's username; the email match wins, so the result is predictable.
        context.Users
            .Include(u => u.Details)
            .Where(u => u.Email == login || u.Username == login)
            .OrderBy(u => u.Email == login ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

    /// <inheritdoc />
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) =>
        context.Users.Include(u => u.Details).SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

    /// <inheritdoc />
    public Task<bool> AnyAdminAsync(CancellationToken cancellationToken) =>
        context.Users.AnyAsync(u => u.AccessId == AccessId.Admin, cancellationToken);

    /// <inheritdoc />
    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(u => u.Email == email, cancellationToken);

    /// <inheritdoc />
    public Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken) =>
        context.Users.AnyAsync(u => u.Username == username, cancellationToken);

    /// <inheritdoc />
    public void Add(User user) => context.Users.Add(user);
}
