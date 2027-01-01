using Identity.Domain.Accounts;
using Identity.Domain.Apps;

namespace Identity.UnitTests.Domain.Accounts;

/// <summary>A person has at most one role in each app, and none in an app they have no access to.</summary>
public class UserRoleTests
{
    private static readonly App Conference = TestApps.Conference();
    private static readonly App Hub = TestApps.Hub();

    private static User NewUser() => User.Create("Ana", "Reyes", "ana@example.com", "ana", "hash").Value;

    [Test]
    public void NewUser_HasNoRoleInAnyApp()
    {
        User user = NewUser();

        Assert.Multiple(() =>
        {
            Assert.That(user.Roles, Is.Empty);
            Assert.That(user.RoleIn(Conference.Code), Is.Null);
            Assert.That(user.RoleIn(App.HubCode), Is.Null);
        });
    }

    [Test]
    public void GiveRole_KeepsWhoWhichAppAndWhichRole()
    {
        User user = NewUser();

        user.GiveRole(Conference.FindRole("Host")!);

        UserAppRole role = user.Roles.Single();
        Assert.Multiple(() =>
        {
            Assert.That(role.UserId, Is.EqualTo(user.Id));
            Assert.That(role.AppCode, Is.EqualTo("conference"));
            Assert.That(role.RoleName, Is.EqualTo("Host"));
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Host"));
        });
    }

    [Test]
    public void GiveRole_InASecondApp_KeepsBoth()
    {
        User user = NewUser();

        user.GiveRole(Conference.FindRole("Host")!);
        user.GiveRole(Hub.FindRole(AppRole.HubAdmin)!);

        Assert.Multiple(() =>
        {
            Assert.That(user.Roles, Has.Count.EqualTo(2));
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Host"));
            Assert.That(user.RoleIn(App.HubCode), Is.EqualTo("Admin"));
        });
    }

    [Test]
    public void GiveRole_InTheSameApp_ReplacesTheFirst()
    {
        User user = NewUser();
        user.GiveRole(Conference.FindRole("Host")!);
        user.GiveRole(Hub.FindRole(AppRole.HubAdmin)!);

        user.GiveRole(Conference.FindRole("Speaker")!);

        Assert.Multiple(() =>
        {
            Assert.That(user.Roles, Has.Count.EqualTo(2));
            Assert.That(user.RoleIn("conference"), Is.EqualTo("Speaker"));
            Assert.That(user.RoleIn(App.HubCode), Is.EqualTo("Admin"));
        });
    }

    [Test]
    public void RoleIn_IsExactAboutTheCode()
    {
        User user = NewUser();
        user.GiveRole(Conference.FindRole("Host")!);

        Assert.That(user.RoleIn("Conference"), Is.Null);
    }
}
