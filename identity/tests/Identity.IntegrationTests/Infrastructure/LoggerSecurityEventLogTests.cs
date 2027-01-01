using Identity.Infrastructure.Security;
using Identity.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.Logging;

namespace Identity.IntegrationTests.Infrastructure;

/// <summary>
/// What a hub admin did is in the log in one line: whose account, what changed, and who did it. Two IDs are easy to swap
/// without anyone noticing, so the whole text is checked.
/// </summary>
public class LoggerSecurityEventLogTests
{
    private static readonly Guid Ana = new("0197a0b0-0000-7000-8000-00000000000a");
    private static readonly Guid Boss = new("0197a0b0-0000-7000-8000-00000000000b");

    private static IEnumerable<TestCaseData> Events()
    {
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.AccountCreated(Ana, Boss),
            $"User {Ana} was created by {Boss}.").SetArgDisplayNames("AccountCreated");
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.AccountTurnedOff(Ana, Boss),
            $"User {Ana} was turned off by {Boss}.").SetArgDisplayNames("AccountTurnedOff");
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.AccountTurnedOn(Ana, Boss),
            $"User {Ana} was turned on by {Boss}.").SetArgDisplayNames("AccountTurnedOn");
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.RoleGiven(Ana, "conference", "Host", Boss),
            $"User {Ana} was given the role Host in app conference by {Boss}.").SetArgDisplayNames("RoleGiven");
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.RoleChanged(Ana, "conference", "Host", "Speaker", Boss),
            $"The role of user {Ana} in app conference was changed from Host to Speaker by {Boss}.").SetArgDisplayNames("RoleChanged");
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.RoleRemoved(Ana, "conference", "Host", Boss),
            $"User {Ana} lost the role Host in app conference; removed by {Boss}.").SetArgDisplayNames("RoleRemoved");
        yield return new TestCaseData(
            (LoggerSecurityEventLog log) => log.ResetCodeCreated(Ana, Boss),
            $"A password reset code for user {Ana} was created by {Boss}.").SetArgDisplayNames("ResetCodeCreated");
    }

    [TestCaseSource(nameof(Events))]
    public void AnEventOfAHubAdmin_SaysWhoseAccountAndWhoDidIt(Action<LoggerSecurityEventLog> write, string expected)
    {
        CapturingLogger<LoggerSecurityEventLog> logger = new();

        write(new LoggerSecurityEventLog(logger));

        Assert.That(logger.Entries, Is.EqualTo(new[] { new CapturedLogEntry(LogLevel.Information, expected) }));
    }
}
