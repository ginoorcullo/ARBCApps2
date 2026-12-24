namespace Conference.Application.Abstractions;

/// <summary>
/// Records security events with ids and times only (FR-028). No method takes a password, token or code, so none
/// can be logged by mistake.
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
    /// <param name="createdBy">Who created it (an Admin, or the system identity for the first Admin).</param>
    void AccountCreated(Guid userId, Guid createdBy);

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
