using Shared.Domain;

namespace Shared.UnitTests.Domain;

public class SystemIdentityTests
{
    /// <summary>Stored rows and seed data hold this value, so a change here would no longer match them.</summary>
    [Test]
    public void Id_NeverChanges()
    {
        Assert.That(SystemIdentity.Id, Is.EqualTo(Guid.Parse("00000000-0000-0000-0000-000000000001")));
    }
}
