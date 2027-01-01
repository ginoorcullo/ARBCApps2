using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>Expected failures of the sign-in, session and password operations.</summary>
public static class AuthErrors
{
    /// <summary>
    /// Wrong password, unknown login, or an account that is locked or turned off. One message for all, so it never reveals
    /// whether an account exists.
    /// </summary>
    public static readonly Error InvalidCredentials =
        new("Auth.InvalidCredentials", "Invalid username, email or password.", ErrorType.Unauthorized);

    /// <summary>The refresh token is unknown, used, revoked or expired, or its account is gone or turned off.</summary>
    public static readonly Error InvalidRefreshToken =
        new("Auth.InvalidRefreshToken", "The session has ended. Please sign in again.", ErrorType.Unauthorized);

    /// <summary>Another account already uses this email (ignoring letter case).</summary>
    public static readonly Error EmailInUse =
        new("Auth.EmailInUse", "This email is already in use.", ErrorType.Conflict);

    /// <summary>Another account already uses this username (ignoring letter case).</summary>
    public static readonly Error UsernameTaken =
        new("Auth.UsernameTaken", "This username is already taken.", ErrorType.Conflict);

    /// <summary>Change-password with a wrong current password.</summary>
    public static readonly Error CurrentPasswordIncorrect =
        new("Auth.CurrentPasswordIncorrect", "The current password is incorrect.");

    /// <summary>The new password is the same as the current one.</summary>
    public static readonly Error PasswordUnchanged =
        new("Auth.PasswordUnchanged", "The new password must be different from the current one.");

    /// <summary>Change-password while the account is locked. The user is signed in, so saying so reveals nothing.</summary>
    public static readonly Error AccountLocked =
        new("Auth.AccountLocked", "Too many failed attempts. Try again later.", ErrorType.TooManyRequests);

    /// <summary>The reset code is unknown, used, cancelled or expired. One message for all of them.</summary>
    public static readonly Error InvalidResetCode =
        new("Auth.InvalidResetCode", "The reset code is invalid or has expired.");

    /// <summary>
    /// The signed-in user's account no longer exists, or it was turned off while their access token was still valid.
    /// </summary>
    public static readonly Error UserNotFound =
        new("Auth.UserNotFound", "This account is no longer available. Please sign in again.", ErrorType.Unauthorized);
}
