using Identity.Domain.Accounts;
using Identity.Domain.Apps;
using Shared.Domain;

namespace Identity.UnitTests.Domain.Accounts;

/// <summary>There is always a hub admin whose account is on, also when two are taken away at the same moment.</summary>
public class HubAdminRuleTests
{
    [Test]
    public void TheLastOne_CannotBeTakenAway()
    {
        App hub = TestApps.Hub();

        Result result = HubAdminRule.TakeAwayOne(hub, otherHubAdmins: 0);

        Assert.Multiple(() =>
        {
            Assert.That(result.Error, Is.EqualTo(AccountErrors.LastHubAdmin));
            Assert.That(hub.Version, Is.Zero);
        });
    }

    [TestCase(1)]
    [TestCase(5)]
    public void WithOthersLeft_ItIsAllowed_AndRaisesTheVersion(int others)
    {
        App hub = TestApps.Hub();

        Result result = HubAdminRule.TakeAwayOne(hub, others);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(hub.Version, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnotherApp_IsAMistakeInTheCode() =>
        Assert.That(() => HubAdminRule.TakeAwayOne(TestApps.Conference(), 1), Throws.ArgumentException);
}
