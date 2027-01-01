using Identity.Domain.Accounts;

namespace Identity.Application.Accounts;

/// <summary>An account as a hub admin sees it. Never contains password data.</summary>
/// <param name="Id">The account's ID.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Roles">Their role in each app, by the app's code. An app that isn't in it is an app they can't open.</param>
/// <param name="IsActive">Whether the account is turned on.</param>
public sealed record AccountDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Username,
    IReadOnlyDictionary<string, string> Roles,
    bool IsActive)
{
    /// <summary>Describes an account after a command changed it.</summary>
    /// <param name="user">The account, loaded with its roles.</param>
    /// <returns>The account as it is now.</returns>
    public static AccountDto From(User user) => new(
        user.Id,
        user.FirstName,
        user.LastName,
        user.Email,
        user.Username,
        user.Roles.ToDictionary(role => role.AppCode, role => role.RoleName),
        user.IsActive);
}
