using Conference.Domain.Users;

namespace Conference.Application.Abstractions.Persistence;

/// <summary>
/// Loads and adds accounts for commands. Lookups by email or username ignore letter case.
/// Changes are saved by <see cref="IUnitOfWork"/>.
/// </summary>
public interface IUserRepository
{
    /// <summary>Finds a user by id, with their sign-in details.</summary>
    /// <param name="id">The user id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Finds a user whose email or username equals <paramref name="login"/>, with their sign-in details.</summary>
    /// <param name="login">An email or a username, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken);

    /// <summary>Finds a user by email, ignoring letter case, with their sign-in details.</summary>
    /// <param name="email">The email, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Whether any account holds the Admin access level.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns><see langword="true"/> when at least one Admin exists.</returns>
    Task<bool> AnyAdminAsync(CancellationToken cancellationToken);

    /// <summary>Whether an account already uses this email, ignoring letter case.</summary>
    /// <param name="email">The email, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns><see langword="true"/> when the email is taken.</returns>
    Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken);

    /// <summary>Whether an account already uses this username, ignoring letter case.</summary>
    /// <param name="username">The username, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns><see langword="true"/> when the username is taken.</returns>
    Task<bool> UsernameExistsAsync(string username, CancellationToken cancellationToken);

    /// <summary>Adds a new user; saved by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    /// <param name="user">The user.</param>
    void Add(User user);
}
