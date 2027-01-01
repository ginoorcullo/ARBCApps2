using Identity.Domain.Accounts;
using Identity.Domain.Apps;

namespace Identity.UnitTests.Domain.Accounts;

/// <summary>Turning an account off keeps its roles, so turning it on again restores them.</summary>
public class UserActiveTests
{
    private static User NewUser()
    {
        User user = User.Create("Ana", "Reyes", "ana@example.com", "ana", "hash").Value;
        user.GiveRole(TestApps.Conference().FindRole("Host")!);
        user.GiveRole(TestApps.Hub().FindRole(AppRole.HubAdmin)!);
        return user;
    }

    [Test]
    public void TurnOff_KeepsTheRoles()
    {
        User user = NewUser();

        user.TurnOff();

        Assert.Multiple(() =>
        {
            Assert.That(user.IsActive, Is.False);
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Host"));
            Assert.That(user.IsHubAdmin, Is.True);
        });
    }

    [Test]
    public void TurnOn_AfterTurnOff_GivesTheSameAccountBack()
    {
        User user = NewUser();
        user.TurnOff();

        user.TurnOn();

        Assert.Multiple(() =>
        {
            Assert.That(user.IsActive, Is.True);
            Assert.That(user.Roles, Has.Count.EqualTo(2));
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Host"));
        });
    }
}
