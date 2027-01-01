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
    public void RoleChanged(Guid userId, string appCode, string oldRoleName, string newRoleName, Guid changedBy) =>
        Events.Add($"RoleChanged:{userId}:{appCode}:{oldRoleName}:{newRoleName}:{changedBy}");

    /// <inheritdoc />
    public void RoleRemoved(Guid userId, string appCode, string roleName, Guid removedBy) =>
        Events.Add($"RoleRemoved:{userId}:{appCode}:{roleName}:{removedBy}");

    /// <inheritdoc />
    public void AccountTurnedOff(Guid userId, Guid turnedOffBy) => Events.Add($"AccountTurnedOff:{userId}:{turnedOffBy}");

    /// <inheritdoc />
    public void AccountTurnedOn(Guid userId, Guid turnedOnBy) => Events.Add($"AccountTurnedOn:{userId}:{turnedOnBy}");

    /// <inheritdoc />
    public void ResetCodeCreated(Guid userId, Guid createdBy) => Events.Add($"ResetCodeCreated:{userId}:{createdBy}");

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
