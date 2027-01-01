using Identity.Application.Accounts;
using Identity.Application.Auth;
using Identity.Application.People;

namespace Identity.Application.Abstractions.Persistence;

/// <summary>Read-only queries about accounts, projected straight to DTOs. None of them reads a password hash.</summary>
public interface IAccountQueries
{
    /// <summary>Reads a person's own profile, with their role in each app.</summary>
    /// <param name="userId">The user id.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The profile, or <see langword="null"/> when the user doesn't exist.</returns>
    Task<UserProfileDto?> GetProfileAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Reads every account, turned on or off, with its role in each app.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The accounts, sorted by last then first name, ignoring letter case.</returns>
    Task<IReadOnlyList<AccountDto>> ListAccountsAsync(CancellationToken cancellationToken);

    /// <summary>Reads who has one role in one app. Accounts that are turned off are left out.</summary>
    /// <param name="appCode">The app.</param>
    /// <param name="roleName">The role in that app.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>IDs and names only, sorted by last then first name, ignoring letter case.</returns>
    Task<IReadOnlyList<PersonDto>> ListPeopleAsync(string appCode, string roleName, CancellationToken cancellationToken);
}
