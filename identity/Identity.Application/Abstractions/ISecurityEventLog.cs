namespace Identity.Application.Abstractions;

/// <summary>
/// Records security events with ids and times only. No method takes a password, token or code, so none can be logged by
/// mistake.
/// </summary>
public interface ISecurityEventLog
{
    /// <summary>A user signed in.</summary>
    /// <param name="userId">The user.</param>
    void SignInSucceeded(Guid userId);

    /// <summary>A sign-in failed.</summary>
    /// <param name="userId">The user, or <see langword="null"/> when the login matched no account.</param>
    void SignInFailed(Guid? userId);

    /// <summary>An account was locked after too many failures.</summary>
    /// <param name="userId">The user.</param>
    void AccountLockedOut(Guid userId);

    /// <summary>An account was created.</summary>
    /// <param name="userId">The new user.</param>
    /// <param name="createdBy">Who created it (a hub admin, or the system identity for the first hub admin).</param>
    void AccountCreated(Guid userId, Guid createdBy);

    /// <summary>An account was turned off, which also ended its sessions and cancelled its reset codes.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="turnedOffBy">The hub admin who did it.</param>
    void AccountTurnedOff(Guid userId, Guid turnedOffBy);

    /// <summary>An account was turned on again.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="turnedOnBy">The hub admin who did it.</param>
    void AccountTurnedOn(Guid userId, Guid turnedOnBy);

    /// <summary>A person who had no role in an app was given one.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="appCode">The app.</param>
    /// <param name="roleName">The role they have now.</param>
    /// <param name="givenBy">Who gave it (a hub admin, or the system identity for the first hub admin).</param>
    void RoleGiven(Guid userId, string appCode, string roleName, Guid givenBy);

    /// <summary>A person's role in an app was replaced by another one.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="appCode">The app.</param>
    /// <param name="oldRoleName">The role they had.</param>
    /// <param name="newRoleName">The role they have now.</param>
    /// <param name="changedBy">The hub admin who did it.</param>
    void RoleChanged(Guid userId, string appCode, string oldRoleName, string newRoleName, Guid changedBy);

    /// <summary>A person's role in an app was removed. Its row is deleted, so this is the only record of who did it.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="appCode">The app.</param>
    /// <param name="roleName">The role they had.</param>
    /// <param name="removedBy">The hub admin who did it.</param>
    void RoleRemoved(Guid userId, string appCode, string roleName, Guid removedBy);

    /// <summary>A hub admin created a password reset code for someone.</summary>
    /// <param name="userId">Whose password it resets.</param>
    /// <param name="createdBy">The hub admin.</param>
    void ResetCodeCreated(Guid userId, Guid createdBy);

    /// <summary>A user changed their password.</summary>
    /// <param name="userId">The user.</param>
    void PasswordChanged(Guid userId);

    /// <summary>A password reset was requested.</summary>
    /// <param name="userId">The user, or <see langword="null"/> when the email matched no account.</param>
    void PasswordResetRequested(Guid? userId);

    /// <summary>A password was reset with a code.</summary>
    /// <param name="userId">The user.</param>
    void PasswordResetCompleted(Guid userId);

    /// <summary>An already-used refresh token was presented again; the session was ended.</summary>
    /// <param name="userId">The token's user.</param>
    /// <param name="sessionId">The session that was ended.</param>
    void RefreshTokenReuseDetected(Guid userId, Guid sessionId);
}
