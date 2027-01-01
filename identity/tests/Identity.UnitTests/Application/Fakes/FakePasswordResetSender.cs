using Identity.Application.Abstractions;

namespace Identity.UnitTests.Application.Fakes;

/// <summary>Records every delivered code instead of sending it.</summary>
public sealed class FakePasswordResetSender : IPasswordResetSender
{
    /// <summary>The deliveries, in order.</summary>
    public List<SentResetCode> Sent { get; } = [];

    /// <summary>Whether codes reach their owner; true unless a test says otherwise, as in Development.</summary>
    public bool CanDeliver { get; set; } = true;

    /// <inheritdoc />
    public Task SendAsync(string email, string code, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        Sent.Add(new SentResetCode(email, code, expiresAt));
        return Task.CompletedTask;
    }
}

/// <summary>One delivery recorded by <see cref="FakePasswordResetSender"/>.</summary>
/// <param name="Email">Where it went.</param>
/// <param name="Code">The plain code.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record SentResetCode(string Email, string Code, DateTimeOffset ExpiresAt);
