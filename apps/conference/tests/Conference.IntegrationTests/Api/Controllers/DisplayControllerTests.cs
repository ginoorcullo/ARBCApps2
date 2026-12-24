using System.Reflection;
using Conference.Api.Authentication;
using Conference.Api.Controllers;
using Microsoft.AspNetCore.Authorization;

namespace Conference.IntegrationTests.Api.Controllers;

/// <summary>
/// Who may use the display operations (FR-023, FR-027; feature 015): only an Admin reads what the screen shows;
/// Co-Hosts, Hosts and Admins read the switch (the host screen marks the on-screen question); Hosts and Admins work it.
/// </summary>
public class DisplayControllerTests
{
    private static string? Policy(string action) =>
        typeof(DisplayController).GetMethod(action)?.GetCustomAttribute<AuthorizeAttribute>()?.Policy;

    [Test]
    public void GetDisplay_IsAdminOnly() =>
        Assert.That(Policy(nameof(DisplayController.GetDisplay)), Is.EqualTo(AuthPolicies.AdminOnly));

    [Test]
    public void GetDisplaySwitch_IsCoHostOrAbove() =>
        Assert.That(Policy(nameof(DisplayController.GetDisplaySwitch)), Is.EqualTo(AuthPolicies.CoHostOrAbove));

    [Test]
    public void SetDisplaySwitch_IsHostOrAdmin() =>
        Assert.That(Policy(nameof(DisplayController.SetDisplaySwitch)), Is.EqualTo(AuthPolicies.HostOrAdmin));
}
