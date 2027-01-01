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
    public void OnlyTheseControllersExist()
    {
        string[] controllers = _actions.Select(a => a.ControllerName).Distinct().Order().ToArray();

        Assert.That(controllers, Is.EqualTo(new[] { "Accounts", "Apps", "Auth" }));
    }

    [TestCase("Accounts", 6)]
    [TestCase("Apps", 2)]
    [TestCase("Auth", 7)]
    public void EachController_HasItsActionsUnderItsOwnAddress(string controller, int count)
    {
        List<ControllerActionDescriptor> actions = _actions.Where(a => a.ControllerName == controller).ToList();

        Assert.That(actions, Has.Count.EqualTo(count));
        Assert.That(actions.Select(a => a.AttributeRouteInfo?.Template),
            Has.All.StartsWith($"api/identity/{controller}").IgnoreCase);
    }
}
