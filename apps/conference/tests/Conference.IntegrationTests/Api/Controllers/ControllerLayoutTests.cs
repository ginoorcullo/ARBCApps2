using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api.Controllers;

/// <summary>
/// Guards the separation between the authentication, questions and display areas.
/// </summary>
public class ControllerLayoutTests
{
    // Submit, List, GetById, Queue, Reject, MarkDone, SendBack, GetQueue, SaveQueueOrder (feature 005).
    private const int QuestionsActionCount = 9;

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
    public void OnlyAuthDisplayPresentationsAndQuestionsControllersExist()
    {
        string[] controllers = _actions.Select(a => a.ControllerName).Distinct().Order().ToArray();

        Assert.That(controllers, Is.EqualTo(new[] { "Auth", "Display", "Presentations", "Questions" }));
    }

    [Test]
    public void PresentationsController_HasItsActionsUnderApiPresentations()
    {
        // Features 016 and 017, contracts/presentations-api.md: eleven actions (ListSpeakers since feature 017).
        List<ControllerActionDescriptor> presentations = _actions.Where(a => a.ControllerName == "Presentations").ToList();

        Assert.That(presentations, Has.Count.EqualTo(11));
        Assert.That(presentations.Select(a => a.AttributeRouteInfo?.Template), Has.All.StartsWith("api/conference/presentations").IgnoreCase);
    }

    [Test]
    public void DisplayController_HasThreeActionsUnderApiDisplay()
    {
        List<ControllerActionDescriptor> display = _actions.Where(a => a.ControllerName == "Display").ToList();

        Assert.That(display, Has.Count.EqualTo(3));
        Assert.That(display.Select(a => a.AttributeRouteInfo?.Template),
            Has.All.StartsWith("api/conference/display").IgnoreCase);
    }

    [Test]
    public void AuthController_HasEightActionsUnderApiAuth()
    {
        List<ControllerActionDescriptor> auth = _actions.Where(a => a.ControllerName == "Auth").ToList();

        Assert.That(auth, Has.Count.EqualTo(8));
        Assert.That(auth.Select(a => a.AttributeRouteInfo?.Template),
            Has.All.StartsWith("api/conference/auth").IgnoreCase);
    }

    [Test]
    public void QuestionsController_HasItsActionsUnderApiQuestions()
    {
        List<ControllerActionDescriptor> questions = _actions.Where(a => a.ControllerName == "Questions").ToList();

        Assert.That(questions, Has.Count.EqualTo(QuestionsActionCount));
        Assert.That(questions.Select(a => a.AttributeRouteInfo?.Template),
            Has.All.StartsWith("api/conference/questions").IgnoreCase);
    }
}
