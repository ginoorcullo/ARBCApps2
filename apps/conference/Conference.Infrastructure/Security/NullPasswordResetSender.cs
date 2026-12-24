using Conference.Application.Abstractions;

namespace Conference.Infrastructure.Security;

/// <summary>
/// Drops the reset code. Used outside Development until email delivery exists (ai-context/pending-todo.md), so a
/// hosted environment never writes codes to its logs (FR-023).
/// </summary>
public sealed class NullPasswordResetSender : IPasswordResetSender
{
    /// <inheritdoc />
    public Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
