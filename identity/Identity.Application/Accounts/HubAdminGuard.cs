using Identity.Application.Abstractions.Persistence;
using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Shared.Domain;

namespace Identity.Application.Accounts;

/// <summary>
/// Applies <see cref="HubAdminRule"/> with what is in the database. Every use case that takes away a hub admin calls it, so
/// they all follow the same steps in the same order.
/// </summary>
/// <param name="apps">Loads the hub, whose version the rule raises.</param>
/// <param name="users">Counts the other hub admins.</param>
public sealed class HubAdminGuard(IAppRepository apps, IUserRepository users)
{
    /// <summary>
    /// Checks that <paramref name="hubAdmin"/> may stop being one. The caller then makes the change and saves it, together
    /// with the hub's new version.
    /// </summary>
    /// <param name="hubAdmin">The hub admin to take away.</param>
    /// <param name="cancellationToken">Cancels the queries.</param>
    /// <returns>Success, or <see cref="AccountErrors.LastHubAdmin"/>.</returns>
    public async Task<Result> TakeAwayAsync(User hubAdmin, CancellationToken cancellationToken)
    {
        // The hub first, then the count. The other way around, someone could take away a hub admin in between: the count
        // would still include that one, and the version would already be the new one, so saving would find no conflict.
        App hub = await apps.GetByCodeAsync(App.HubCode, cancellationToken)
            ?? throw new InvalidOperationException("The hub isn't in the database. Apply the migrations first.");
        int others = await users.CountOtherActiveHubAdminsAsync(hubAdmin.Id, cancellationToken);

        return HubAdminRule.TakeAwayOne(hub, others);
    }
}
