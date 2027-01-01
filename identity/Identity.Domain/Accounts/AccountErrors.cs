using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>Expected failures when accounts and roles are managed.</summary>
public static class AccountErrors
{
    /// <summary>The account is turned off, so it can't be given what was asked for.</summary>
    public static readonly Error TurnedOff =
        new("Accounts.TurnedOff", "This account is turned off.", ErrorType.Conflict);
}
