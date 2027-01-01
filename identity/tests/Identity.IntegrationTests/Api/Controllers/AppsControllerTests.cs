using System.Reflection;
using Identity.Api.Authentication;
using Identity.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace Identity.IntegrationTests.Api.Controllers;

/// <summary>
/// The list of apps is for hub admins, and the people in an app for anyone who is signed in; the handler then asks for a role
/// in that app. There is no rule on the controller, so every action needs its own.
/// </summary>
public class AppsControllerTests
{
    private static IEnumerable<MethodInfo> Actions => typeof(AppsController)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Test]
    public void EveryAction_HasItsOwnRule()
    {
        Dictionary<string, string?> policies = Actions.ToDictionary(
            action => action.Name,
            action => action.GetCustomAttribute<AuthorizeAttribute>() is { } authorize ? authorize.Policy ?? "signed in" : null);

        Assert.That(policies, Is.EquivalentTo(new Dictionary<string, string?>
        {
            [nameof(AppsController.ListApps)] = AuthPolicies.HubAdminOnly,
            [nameof(AppsController.ListPeople)] = "signed in",
        }));
    }

    [Test]
    public void NoAction_AllowsAnonymous() =>
        Assert.That(Actions.Where(action => action.GetCustomAttribute<AllowAnonymousAttribute>() is not null), Is.Empty);
}
