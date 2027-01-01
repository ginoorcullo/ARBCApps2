using Identity.Domain.Apps;
using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>
/// Once there is a hub admin, there is always one whose account is turned on. Without one, nobody could manage accounts any
/// more.
/// </summary>
public static class HubAdminRule
{
    /// <summary>
    /// Checks that a hub admin may be taken away, by removing the role or turning the account off. If so, it also raises the
    /// hub's version, so a second one that is taken away at the same moment is refused when it is saved.
    /// </summary>
    /// <param name="hub">The app <see cref="App.HubCode"/>, loaded before the others were counted.</param>
    /// <param name="otherHubAdmins">How many other hub admins there are whose account is turned on.</param>
    /// <returns>Success, or <see cref="AccountErrors.LastHubAdmin"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="hub"/> is another app. This is a mistake in the code.</exception>
    public static Result TakeAwayOne(App hub, int otherHubAdmins)
    {
        if (hub.Code != App.HubCode)
        {
            throw new ArgumentException($"Hub admins belong to the app '{App.HubCode}', not '{hub.Code}'.", nameof(hub));
        }

        if (otherHubAdmins < 1)
        {
            return Result.Failure(AccountErrors.LastHubAdmin);
        }

        hub.RaiseVersion();
        return Result.Success();
    }
}
