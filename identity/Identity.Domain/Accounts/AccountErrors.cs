using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>Expected failures when accounts and roles are managed.</summary>
public static class AccountErrors
{
    /// <summary>No account has the given ID.</summary>
    public static readonly Error NotFound =
        new("Accounts.NotFound", "There is no account with this ID.", ErrorType.NotFound);

    /// <summary>The app doesn't exist, or it exists and doesn't have that role.</summary>
    public static readonly Error UnknownRole =
        new("Accounts.UnknownRole", "This app doesn't exist, or it doesn't have this role.");

    /// <summary>The change would leave the hub without a hub admin who can sign in.</summary>
    public static readonly Error LastHubAdmin =
        new("Accounts.LastHubAdmin", "This is the last hub admin whose account is turned on. Make someone else a hub admin first.", ErrorType.Conflict);

    /// <summary>The account is turned off, so it can't be given what was asked for.</summary>
    public static readonly Error TurnedOff =
        new("Accounts.TurnedOff", "This account is turned off.", ErrorType.Conflict);

    /// <summary>Someone else changed the hub admins, or this account, at the same moment. Nothing was saved.</summary>
    public static readonly Error ChangedByOthers =
        new("Accounts.ChangedByOthers", "Someone else made a change at the same moment. Load the accounts again and retry.", ErrorType.Conflict);
}
