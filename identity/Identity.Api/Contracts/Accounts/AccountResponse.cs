using Identity.Application.Accounts;

namespace Identity.Api.Contracts.Accounts;

/// <summary>An account as a hub admin sees it: the profile, and whether it is turned on. Never contains password data.</summary>
/// <param name="Id">The account's ID.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Roles">
/// Their role in each app, by the app's code, for example <c>{ "hub": "Admin", "conference": "Host" }</c>.
/// </param>
/// <param name="IsActive">Whether the account is turned on.</param>
public sealed record AccountResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Username,
    IReadOnlyDictionary<string, string> Roles,
    bool IsActive)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="account">The account.</param>
    /// <returns>The response body.</returns>
    public static AccountResponse From(AccountDto account) => new(
        account.Id,
        account.FirstName,
        account.LastName,
        account.Email,
        account.Username,
        account.Roles,
        account.IsActive);
}
