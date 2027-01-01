namespace Identity.Application.Abstractions;

/// <summary>
/// Delivers a password reset code that someone requested for themselves. In Development it goes to the console log. No
/// other environment can deliver one yet; sending emails later means adding one more sender.
/// </summary>
public interface IPasswordResetSender
{
    /// <summary>
    /// Whether codes reach their owner. If not, a request must leave the database as it is: a new code would cancel the
    /// one a hub admin may just have handed over, and nobody would ever receive the new one.
    /// </summary>
    bool CanDeliver { get; }

    /// <summary>Delivers the code.</summary>
    /// <param name="email">The account's email.</param>
    /// <param name="code">The plain code; the only time it exists outside the client.</param>
    /// <param name="expiresAt">When the code stops working.</param>
    /// <param name="cancellationToken">Cancels the delivery.</param>
    /// <returns>A task that completes when the code was handed over.</returns>
    Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken);
}
