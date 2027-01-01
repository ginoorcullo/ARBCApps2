using System.Reflection;
using Identity.Api.Authentication;
using Identity.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace Identity.IntegrationTests.Api.Controllers;

/// <summary>
/// Every account operation is for hub admins. The rule is on the controller, so an operation added later has it too, unless
/// someone makes it anonymous.
/// </summary>
public class AccountsControllerTests
{
    [Test]
    public void TheWholeController_IsForHubAdmins() =>
        Assert.That(
            typeof(AccountsController).GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo(AuthPolicies.HubAdminOnly));

    [Test]
    public void NoAction_AllowsAnonymous()
    {
        MethodInfo[] actions = typeof(AccountsController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        Assert.Multiple(() =>
        {
            Assert.That(actions, Has.Length.EqualTo(6));
            Assert.That(
                actions.Where(action => action.GetCustomAttribute<AllowAnonymousAttribute>() is not null).Select(action => action.Name),
                Is.Empty);
        });
    }
}
