using System.Net;
using System.Reflection;
using Conference.Api.Authentication;
using Conference.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace Conference.IntegrationTests.Api.Controllers;

/// <summary>
/// Every authentication operation declares who may call it. Read from the attributes, so a missing
/// <c>[Authorize]</c> fails here even if no endpoint test happens to call that operation anonymously.
/// </summary>
public class AuthControllerTests
{
    private static AuthorizeAttribute? Authorize(MethodInfo action) =>
        action.GetCustomAttribute<AuthorizeAttribute>() ?? typeof(AuthController).GetCustomAttribute<AuthorizeAttribute>();

    private static MethodInfo Action(string name) =>
        typeof(AuthController).GetMethod(name, BindingFlags.Public | BindingFlags.Instance)
        ?? throw new InvalidOperationException($"AuthController has no action named {name}.");

    [Test]
    public void Signup_IsAdminOnly()
    {
        Assert.That(Authorize(Action(nameof(AuthController.Signup)))?.Policy, Is.EqualTo(AuthPolicies.AdminOnly));
    }

    [TestCase(nameof(AuthController.GetCurrentUser))]
    [TestCase(nameof(AuthController.ChangePassword))]
    public void SignedInOperations_RequireAToken(string action)
    {
        MethodInfo method = Action(action);

        Assert.Multiple(() =>
        {
            Assert.That(Authorize(method), Is.Not.Null);
            Assert.That(method.GetCustomAttribute<AllowAnonymousAttribute>(), Is.Null);
        });
    }

    // Logout is anonymous on purpose: a client whose access token already expired must still be able to sign out.
    [TestCase(nameof(AuthController.Login))]
    [TestCase(nameof(AuthController.RefreshToken))]
    [TestCase(nameof(AuthController.Logout))]
    [TestCase(nameof(AuthController.ForgotPassword))]
    [TestCase(nameof(AuthController.ResetPassword))]
    public void AnonymousOperations_AllowAnonymous(string action)
    {
        Assert.That(Action(action).GetCustomAttribute<AllowAnonymousAttribute>(), Is.Not.Null);
    }

    [Test]
    public void EveryPublicAction_IsCoveredAbove()
    {
        string[] actions = typeof(AuthController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .ToArray();

        Assert.That(actions, Is.EquivalentTo(new[]
        {
            nameof(AuthController.Signup), nameof(AuthController.GetCurrentUser), nameof(AuthController.ChangePassword),
            nameof(AuthController.Login), nameof(AuthController.RefreshToken), nameof(AuthController.Logout),
            nameof(AuthController.ForgotPassword), nameof(AuthController.ResetPassword),
        }));
    }

    [Test]
    public async Task AnonymousMe_Returns401()
    {
        using ApiFactory factory = new();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync("/api/conference/auth/me");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
