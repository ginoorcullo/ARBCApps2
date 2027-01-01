using Identity.Domain.Accounts;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>
/// Loads and adds accounts for commands. Every user comes with their sign-in details and roles. Lookups by email or
/// username ignore letter case. Changes are saved by <see cref="IUnitOfWork"/>.
/// </summary>
public interface IUserRepository
{
    /// <summary>Finds a user by id.</summary>
    /// <param name="id">The user id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Finds a user whose email or username equals <paramref name="login"/>.</summary>
    /// <param name="login">An email or a username, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken);

    /// <summary>Finds a user by email, ignoring letter case.</summary>
    /// <param name="email">The email, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Finds a user by username only, ignoring letter case.</summary>
    /// <param name="username">The username, already trimmed.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The user, or <see langword="null"/>.</returns>
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken);

    /// <summary>Whether any account is a hub admin, turned on or off.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns><see langword="true"/> when at least one hub admin exists.</returns>
    Task<bool> AnyHubAdminAsync(CancellationToken cancellationToken);

    /// <summary>How many hub admins whose account is turned on there are, apart from one.</summary>
    /// <param name="userId">The one who isn't counted.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The number of others.</returns>
    Task<int> CountOtherActiveHubAdminsAsync(Guid userId, CancellationToken cancellationToken);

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
