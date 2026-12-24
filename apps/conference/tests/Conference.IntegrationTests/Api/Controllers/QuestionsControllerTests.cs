using System.Net;
using System.Reflection;
using Conference.Api.Authentication;
using Conference.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Conference.IntegrationTests.Api.Controllers;

/// <summary>
/// Who may call each questions operation (FR-027, research R8; feature 015). Submitting is open to everyone; reading
/// and sifting the pool needs a Co-Host, Host or Admin; changing the queue needs a Host or Admin. New actions are picked
/// up by reflection and fail until they're given an expected policy.
/// </summary>
public class QuestionsControllerTests
{
    private ApiFactory _factory = null!; // Assigned in OneTimeSetUp before any test runs.
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        _factory = new();
        _client = _factory.CreateClient();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    private static IEnumerable<MethodInfo> Actions() =>
        typeof(QuestionsController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>().Any());

    [Test]
    public void SubmitQuestion_AllowsAnonymous() =>
        Assert.That(
            typeof(QuestionsController).GetMethod(nameof(QuestionsController.SubmitQuestion))?.GetCustomAttribute<AllowAnonymousAttribute>(),
            Is.Not.Null);

    // Feature 015 (contracts/access-api.md): reading and sifting the pool is open to Co-Hosts; changing the queue isn't.
    // Reject is CoHostOrAbove here, and the handler refuses a Co-Host on a queued question (research R4).
    private static readonly Dictionary<string, string> ExpectedPolicies = new()
    {
        [nameof(QuestionsController.ListQuestions)] = AuthPolicies.CoHostOrAbove,
        [nameof(QuestionsController.GetQuestion)] = AuthPolicies.CoHostOrAbove,
        [nameof(QuestionsController.GetQueue)] = AuthPolicies.CoHostOrAbove,
        [nameof(QuestionsController.QueueQuestion)] = AuthPolicies.CoHostOrAbove,
        [nameof(QuestionsController.RejectQuestion)] = AuthPolicies.CoHostOrAbove,
        [nameof(QuestionsController.MarkQuestionDone)] = AuthPolicies.HostOrAdmin,
        [nameof(QuestionsController.SendBackQuestion)] = AuthPolicies.HostOrAdmin,
        [nameof(QuestionsController.SaveQueueOrder)] = AuthPolicies.HostOrAdmin,
    };

    [Test]
    public void EveryOtherAction_HasItsExpectedPolicy()
    {
        List<MethodInfo> others = Actions().Where(method => method.Name != nameof(QuestionsController.SubmitQuestion)).ToList();

        // A new action must be added to ExpectedPolicies, so its access is a decision, not a copy of the one above it.
        Assert.That(others.Select(action => action.Name), Is.EquivalentTo(ExpectedPolicies.Keys));
        Assert.Multiple(() =>
        {
            foreach (MethodInfo action in others)
            {
                Assert.That(action.GetCustomAttribute<AuthorizeAttribute>()?.Policy, Is.EqualTo(ExpectedPolicies[action.Name]), action.Name);
                Assert.That(action.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Null, action.Name);
            }
        });
    }

    [TestCase("/api/conference/questions")]
    [TestCase("/api/conference/questions/1")]
    public async Task Anonymous_Read_Returns401(string path)
    {
        using HttpResponseMessage response = await _client.GetAsync(path);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
