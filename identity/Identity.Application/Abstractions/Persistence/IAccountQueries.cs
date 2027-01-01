using Identity.Application.Auth;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>Read-only queries about accounts, projected straight to DTOs.</summary>
public interface IAccountQueries
{
    /// <summary>Reads a person's own profile, with their role in each app.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The profile, or <see langword="null"/> when the user doesn't exist.</returns>
    Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken);
}
