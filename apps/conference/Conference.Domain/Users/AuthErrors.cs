using Conference.Domain.Common;

namespace Conference.Domain.Users;

/// <summary>Expected failures of the sign-in, session and password operations.</summary>
public static class AuthErrors
{
    /// <summary>Wrong password, unknown login, or locked account. One message for all, so no account is confirmed (FR-010).</summary>
    public static readonly Error InvalidCredentials =
        new("Auth.InvalidCredentials", "Invalid username, email or password.", ErrorType.Unauthorized);

    /// <summary>The refresh token is unknown, used, revoked or expired, or its user no longer exists.</summary>
    public static readonly Error InvalidRefreshToken =
        new("Auth.InvalidRefreshToken", "The session has ended. Please sign in again.", ErrorType.Unauthorized);

    /// <summary>Another account already uses this email (ignoring letter case).</summary>
    public static readonly Error EmailInUse =
        new("Auth.EmailInUse", "This email is already in use.", ErrorType.Conflict);

    /// <summary>Another account already uses this username (ignoring letter case).</summary>
    public static readonly Error UsernameTaken =
        new("Auth.UsernameTaken", "This username is already taken.", ErrorType.Conflict);

    /// <summary>Signup asked for Guest, a number or an unknown access level (Speaker is allowed since feature 016).</summary>
    public static readonly Error AccessLevelNotAllowed =
        new("Auth.AccessLevelNotAllowed", "The access level must be Speaker, Co-Host, Host or Admin.");

    /// <summary>Change-password with a wrong current password.</summary>
    public static readonly Error CurrentPasswordIncorrect =
        new("Auth.CurrentPasswordIncorrect", "The current password is incorrect.");

    /// <summary>The new password is the same as the current one.</summary>
    public static readonly Error PasswordUnchanged =
        new("Auth.PasswordUnchanged", "The new password must be different from the current one.");

    /// <summary>Change-password while the account is locked. The user is signed in, so saying so reveals nothing.</summary>
    public static readonly Error AccountLocked =
        new("Auth.AccountLocked", "Too many failed attempts. Try again later.", ErrorType.TooManyRequests);

    /// <summary>The reset code is unknown, used, cancelled or expired (FR-026).</summary>
    public static readonly Error InvalidResetCode =
        new("Auth.InvalidResetCode", "The reset code is invalid or has expired.");

    /// <summary>The signed-in user's account no longer exists.</summary>
    public static readonly Error UserNotFound =
        new("Auth.UserNotFound", "The account no longer exists. Please sign in again.", ErrorType.Unauthorized);
}
