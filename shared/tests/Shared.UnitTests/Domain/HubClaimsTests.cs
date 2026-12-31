using Shared.Domain;

namespace Shared.UnitTests.Domain;

/// <summary>
/// The exact values, written out: identity and the apps are released separately, so a renamed claim would make a running
/// app refuse everyone.
/// </summary>
public class HubClaimsTests
{
    [Test]
    public void Names_AreTheOnesInTheContract()
    {
        Assert.Multiple(() =>
        {
            Assert.That(HubClaims.Subject, Is.EqualTo("sub"));
            Assert.That(HubClaims.SessionId, Is.EqualTo("sid"));
            Assert.That(HubClaims.Username, Is.EqualTo("unique_name"));
            Assert.That(HubClaims.Name, Is.EqualTo("name"));
            Assert.That(HubClaims.TokenId, Is.EqualTo("jti"));
            Assert.That(HubClaims.Audience, Is.EqualTo("arbc-hub"));
        });
    }

    [TestCase("conference", "role.conference")]
    [TestCase("hub", "role.hub")]
    public void RoleFor_IsOneClaimPerApp(string appCode, string claim)
    {
        Assert.That(HubClaims.RoleFor(appCode), Is.EqualTo(claim));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public void RoleFor_WithoutAnApp_Throws(string? appCode)
    {
        Assert.That(() => HubClaims.RoleFor(appCode!), Throws.InstanceOf<ArgumentException>());
    }
}
