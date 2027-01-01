using Identity.Domain.Accounts;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>Loads and adds password reset codes for commands. Changes are saved by <see cref="IUnitOfWork"/>.</summary>
public interface IPasswordResetCodeRepository
{
    /// <summary>Finds the code whose stored hash is <paramref name="codeHash"/>.</summary>
    /// <param name="codeHash">The SHA-256 hash of the code the user sent.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The code, or <see langword="null"/>.</returns>
    Task<PasswordResetCode?> GetByHashAsync(string codeHash, CancellationToken cancellationToken);

    /// <summary>The user's codes that are neither used nor cancelled, so a new request can cancel them.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The codes (expired ones included; cancelling them is harmless).</returns>
    Task<IReadOnlyList<PasswordResetCode>> GetUsableByUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// How many codes the person requested for themselves at or after <paramref name="since"/>, for the hourly limit. Codes
    /// that a hub admin created don't count.
    /// </summary>
    /// <param name="userId">The user.</param>
    /// <param name="since">The start of the window.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The number of codes requested in the window, whatever their state.</returns>
    Task<int> CountCreatedSinceAsync(Guid userId, DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Adds a new code; saved by the next <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
    /// <param name="code">The code.</param>
    void Add(PasswordResetCode code);
}
