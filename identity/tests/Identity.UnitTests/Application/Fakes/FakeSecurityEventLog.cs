using Identity.Application.Abstractions;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>Records each security event as "Name:ids", in order.</summary>
public sealed class FakeSecurityEventLog : ISecurityEventLog
{
    /// <summary>The recorded events.</summary>
    public List<string> Events { get; } = [];

    /// <inheritdoc />
    public void SignInSucceeded(Guid userId) => Events.Add($"SignInSucceeded:{userId}");

    /// <inheritdoc />
    public void SignInFailed(Guid? userId) => Events.Add($"SignInFailed:{userId}");

    /// <inheritdoc />
    public void AccountLockedOut(Guid userId) => Events.Add($"AccountLockedOut:{userId}");

    /// <inheritdoc />
    public void AccountCreated(Guid userId, Guid createdBy) => Events.Add($"AccountCreated:{userId}:{createdBy}");

    /// <inheritdoc />
    public void RoleGiven(Guid userId, string appCode, string roleName, Guid givenBy) =>
        Events.Add($"RoleGiven:{userId}:{appCode}:{roleName}:{givenBy}");

    /// <inheritdoc />
    public void PasswordChanged(Guid userId) => Events.Add($"PasswordChanged:{userId}");

    /// <inheritdoc />
    public void PasswordResetRequested(Guid? userId) => Events.Add($"PasswordResetRequested:{userId}");

    /// <inheritdoc />
    public void PasswordResetCompleted(Guid userId) => Events.Add($"PasswordResetCompleted:{userId}");

    /// <inheritdoc />
    public void RefreshTokenReuseDetected(Guid userId, Guid sessionId) =>
        Events.Add($"RefreshTokenReuseDetected:{userId}:{sessionId}");
}
