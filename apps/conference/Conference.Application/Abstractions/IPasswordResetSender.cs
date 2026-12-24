namespace Conference.Application.Abstractions;

/// <summary>
/// Delivers a password reset code to its owner (research R7). Today Development writes it to the log and every
/// other environment drops it; an email sender will replace that (ai-context/pending-todo.md).
/// </summary>
public interface IPasswordResetSender
{
    /// <summary>Delivers the code.</summary>
    /// <param name="email">The account's email.</param>
    /// <param name="code">The plain code; the only time it exists outside the client.</param>
    /// <param name="expiresAt">When the code stops working.</param>
    /// <param name="cancellationToken">Cancels the delivery.</param>
    /// <returns>A task that completes when the code was handed over.</returns>
    Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken);
}
