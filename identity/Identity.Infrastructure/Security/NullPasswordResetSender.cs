using Identity.Application.Abstractions;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Can't deliver anything. Used outside Development until email delivery exists, so a hosted service never writes codes to
/// its logs, and a request can't cancel the code a hub admin handed over.
/// </summary>
public sealed class NullPasswordResetSender : IPasswordResetSender
{
    /// <inheritdoc />
    public bool CanDeliver => false;

    /// <inheritdoc />
    public Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
