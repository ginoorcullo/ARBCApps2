using Conference.Domain.References;

namespace Conference.UnitTests.Domain.References;

/// <summary>Who may do what (feature 015, research R2; presenting from feature 016).</summary>
public class AccessPermissionsTests
{
    [TestCase(AccessId.Admin, true, true, true)]
    [TestCase(AccessId.Host, true, true, false)]
    [TestCase(AccessId.CoHost, true, false, false)]
    [TestCase(AccessId.Speaker, false, false, true)]
    [TestCase(AccessId.Guest, false, false, false)]
    public void Level_HasItsPermissions(AccessId level, bool siftsPool, bool managesQueue, bool presents)
    {
        Assert.Multiple(() =>
        {
            Assert.That(AccessPermissions.CanSiftPool(level), Is.EqualTo(siftsPool), nameof(AccessPermissions.CanSiftPool));
            Assert.That(AccessPermissions.CanManageQueue(level), Is.EqualTo(managesQueue), nameof(AccessPermissions.CanManageQueue));
            Assert.That(AccessPermissions.CanPresent(level), Is.EqualTo(presents), nameof(AccessPermissions.CanPresent));
        });
    }

    [Test]
    public void EveryLevel_IsCoveredAbove() =>
        Assert.That(Enum.GetValues<AccessId>(), Is.EquivalentTo(new[]
        {
            AccessId.Admin, AccessId.Host, AccessId.Guest, AccessId.CoHost, AccessId.Speaker,
        }), "A new level needs its own row in Level_HasItsPermissions.");

    [Test]
    public void UnknownLevel_HasNoPermissions()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AccessPermissions.CanSiftPool(null), Is.False);
            Assert.That(AccessPermissions.CanManageQueue(null), Is.False);
            Assert.That(AccessPermissions.CanPresent(null), Is.False);
            Assert.That(AccessPermissions.CanManageQueue((AccessId)99), Is.False);
            Assert.That(AccessPermissions.CanPresent((AccessId)99), Is.False);
        });
    }

    [Test]
    public void EveryQueueManager_CanAlsoSiftThePool() =>
        Assert.That(AccessPermissions.QueueManagers, Is.SubsetOf(AccessPermissions.PoolSifters));

    [Test]
    public void Speaker_IsInNoQuestionList()
    {
        Assert.Multiple(() =>
        {
            Assert.That(AccessPermissions.PoolSifters, Does.Not.Contain(AccessId.Speaker));
            Assert.That(AccessPermissions.QueueManagers, Does.Not.Contain(AccessId.Speaker));
        });
    }
}
