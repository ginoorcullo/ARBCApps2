using Conference.Infrastructure.Security;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.Logging;

namespace Conference.IntegrationTests.Infrastructure;

/// <summary>Development writes the code to the log; every other environment drops it (research R7, FR-023).</summary>
public class PasswordResetSenderTests
{
    private static readonly DateTimeOffset ExpiresAt = new(2026, 1, 1, 9, 30, 0, TimeSpan.Zero);

    [Test]
    public async Task LoggingSender_WritesOneWarningWithTheCodeAndEmail()
    {
        CapturingLogger<LoggingPasswordResetSender> logger = new();

        await new LoggingPasswordResetSender(logger).SendAsync("ana@example.com", "the-code", ExpiresAt, CancellationToken.None);

        CapturedLogEntry entry = logger.Entries.Single();
        Assert.Multiple(() =>
        {
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(entry.Message, Does.Contain("the-code"));
            Assert.That(entry.Message, Does.Contain("ana@example.com"));
            Assert.That(entry.Message, Does.Contain("Development only"));
        });
    }

    [Test]
    public async Task NullSender_CompletesWithoutWritingAnything()
    {
        Task send = new NullPasswordResetSender().SendAsync("ana@example.com", "the-code", ExpiresAt, CancellationToken.None);
        await send;

        Assert.That(send.IsCompletedSuccessfully, Is.True);
    }
}
