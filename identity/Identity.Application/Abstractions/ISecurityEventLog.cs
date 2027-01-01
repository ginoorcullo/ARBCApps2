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

    /// <summary>A person was given a role in an app, instead of none or another one.</summary>
    /// <param name="userId">The person.</param>
    /// <param name="appCode">The app.</param>
    /// <param name="roleName">The role they have now.</param>
    /// <param name="givenBy">Who gave it (a hub admin, or the system identity for the first hub admin).</param>
    void RoleGiven(Guid userId, string appCode, string roleName, Guid givenBy);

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
