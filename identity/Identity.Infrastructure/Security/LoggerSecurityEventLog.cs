using Identity.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Writes security events to the app log. Only ids, app codes and role names are logged; the interface takes no secrets.
/// The log adds the time.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class LoggerSecurityEventLog(ILogger<LoggerSecurityEventLog> logger) : ISecurityEventLog
{
    /// <inheritdoc />
    public void SignInSucceeded(Guid userId) => LogSignInSucceeded(userId);

    /// <inheritdoc />
    public void SignInFailed(Guid? userId) => LogSignInFailed(userId);

    /// <inheritdoc />
    public void AccountLockedOut(Guid userId) => LogAccountLockedOut(userId);

    /// <inheritdoc />
    public void AccountCreated(Guid userId, Guid createdBy) => LogAccountCreated(userId, createdBy);

    /// <inheritdoc />
    public void RoleGiven(Guid userId, string appCode, string roleName, Guid givenBy) =>
        LogRoleGiven(userId, roleName, appCode, givenBy);

    /// <inheritdoc />
    public void PasswordChanged(Guid userId) => LogPasswordChanged(userId);

    /// <inheritdoc />
    public void PasswordResetRequested(Guid? userId) => LogPasswordResetRequested(userId);

    /// <inheritdoc />
    public void PasswordResetCompleted(Guid userId) => LogPasswordResetCompleted(userId);

    /// <inheritdoc />
    public void RefreshTokenReuseDetected(Guid userId, Guid sessionId) => LogRefreshTokenReuseDetected(userId, sessionId);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Sign-in succeeded for user {UserId}.")]
    private partial void LogSignInSucceeded(Guid userId);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Sign-in failed for user {UserId}.")]
    private partial void LogSignInFailed(Guid? userId);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "User {UserId} was locked out after too many failed sign-ins.")]
    private partial void LogAccountLockedOut(Guid userId);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Information, Message = "User {UserId} was created by {CreatedBy}.")]
    private partial void LogAccountCreated(Guid userId, Guid createdBy);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Information, Message = "User {UserId} changed their password.")]
    private partial void LogPasswordChanged(Guid userId);

    [LoggerMessage(EventId = 1006, Level = LogLevel.Information, Message = "Password reset requested for user {UserId}.")]
    private partial void LogPasswordResetRequested(Guid? userId);

    [LoggerMessage(EventId = 1007, Level = LogLevel.Information, Message = "Password reset completed for user {UserId}.")]
    private partial void LogPasswordResetCompleted(Guid userId);

    [LoggerMessage(EventId = 1008, Level = LogLevel.Warning, Message = "Reused refresh token for user {UserId}; session {SessionId} was ended.")]
    private partial void LogRefreshTokenReuseDetected(Guid userId, Guid sessionId);

    [LoggerMessage(EventId = 1009, Level = LogLevel.Information, Message = "User {UserId} was given the role {RoleName} in app {AppCode} by {GivenBy}.")]
    private partial void LogRoleGiven(Guid userId, string roleName, string appCode, Guid givenBy);
}
