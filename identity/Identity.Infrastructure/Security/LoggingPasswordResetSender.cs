using Identity.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Security;

/// <summary>
/// Writes the reset code to the app log, so a developer can copy it from the console.
/// Registered in Development only: anywhere else this would put live codes in the hosted logs.
/// </summary>
/// <param name="logger">The logger.</param>
public sealed partial class LoggingPasswordResetSender(ILogger<LoggingPasswordResetSender> logger) : IPasswordResetSender
{
    /// <inheritdoc />
    public bool CanDeliver => true;

    /// <inheritdoc />
    public Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        LogResetCode(email, code, expiresAt);
        return Task.CompletedTask;
    }

    [LoggerMessage(EventId = 1101, Level = LogLevel.Warning, Message = "Password reset code for {Email}: {Code} (expires {ExpiresAt}). Development only.")]
    private partial void LogResetCode(string email, string code, DateTimeOffset expiresAt);
}
