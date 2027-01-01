using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Identity.IntegrationTests.Api.Controllers;

/// <summary>
/// Guards which controllers exist, and that each has its own part of <c>/api/identity</c>.
/// </summary>
public class ControllerLayoutTests
{
    private ApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private IReadOnlyList<ControllerActionDescriptor> _actions = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new();
        IActionDescriptorCollectionProvider provider =
            _factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>();
        _actions = provider.ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToList();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [Test]
    public void OnlyTheAuthControllerExists()
    {
        string[] controllers = _actions.Select(a => a.ControllerName).Distinct().Order().ToArray();

        Assert.That(controllers, Is.EqualTo(new[] { "Auth" }));
    }

    [Test]
    public void AuthController_HasSevenActionsUnderApiIdentityAuth()
    {
        List<ControllerActionDescriptor> auth = _actions.Where(a => a.ControllerName == "Auth").ToList();

        Assert.That(auth, Has.Count.EqualTo(7));
        Assert.That(auth.Select(a => a.AttributeRouteInfo?.Template),
            Has.All.StartsWith("api/identity/auth").IgnoreCase);
    }
}
