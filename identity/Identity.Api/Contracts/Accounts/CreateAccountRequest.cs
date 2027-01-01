using Identity.Api.Contracts.Auth;
using Identity.Application.Accounts.CreateAccount;

namespace Identity.Api.Contracts.Accounts;

/// <summary>Body of <c>POST /api/identity/accounts</c>.</summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Password">The first password.</param>
/// <param name="Roles">
/// A role per app, by the app's code, for example <c>{ "conference": "Host" }</c>. May be left out: the account then can't
/// open any app yet.
/// </param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record CreateAccountRequest(
    string? FirstName,
    string? LastName,
    string? Email,
    string? Username,
    string? Password,
    Dictionary<string, string?>? Roles)
{
    /// <summary>
    /// Turns the request into its command. Missing fields become empty, so the validator reports them. An app without a role
    /// name becomes an empty one, which no app has.
    /// </summary>
    /// <returns>The command.</returns>
    public CreateAccountCommand ToCommand() => new(
        FirstName ?? string.Empty,
        LastName ?? string.Empty,
        Email ?? string.Empty,
        Username ?? string.Empty,
        Password ?? string.Empty,
        (Roles ?? []).ToDictionary(role => role.Key, role => role.Value ?? string.Empty));
}
