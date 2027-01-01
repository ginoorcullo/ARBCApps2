using Identity.Api.Contracts.Auth;
using Identity.Application.Accounts.GiveRole;

namespace Identity.Api.Contracts.Accounts;

/// <summary>Body of <c>PUT /api/identity/accounts/{id}/roles/{app}</c>.</summary>
/// <param name="Role">The role's name, for example "Host". <c>GET /api/identity/apps</c> lists them.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record GiveRoleRequest(string? Role)
{
    /// <summary>Turns the request into its command. A missing role becomes empty, so the validator reports it.</summary>
    /// <param name="accountId">The account, from the address.</param>
    /// <param name="appCode">The app, from the address.</param>
    /// <returns>The command.</returns>
    public GiveRoleCommand ToCommand(Guid accountId, string appCode) => new(accountId, appCode, Role ?? string.Empty);
}
