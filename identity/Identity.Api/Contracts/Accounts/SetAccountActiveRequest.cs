using Identity.Application.Accounts.SetAccountActive;

namespace Identity.Api.Contracts.Accounts;

/// <summary>Body of <c>PUT /api/identity/accounts/{id}/active</c>.</summary>
/// <param name="IsActive">Whether the account must be turned on.</param>
/// <remarks>Nullable, so leaving it out is reported as a mistake and never turns an account off.</remarks>
public sealed record SetAccountActiveRequest(bool? IsActive)
{
    /// <summary>Turns the request into its command.</summary>
    /// <param name="accountId">The account, from the address.</param>
    /// <returns>The command.</returns>
    public SetAccountActiveCommand ToCommand(Guid accountId) => new(accountId, IsActive);
}
