using System.Security.Claims;
using Identity.Api.Services;
using Microsoft.AspNetCore.Http;
using Shared.Domain;

namespace Identity.IntegrationTests.Api;

public class HttpContextCurrentUserTests
{
    private static HttpContextCurrentUser CurrentUserFor(ClaimsPrincipal? principal)
    {
        HttpContextAccessor accessor = new();
        if (principal is not null)
        {
            accessor.HttpContext = new DefaultHttpContext { User = principal };
        }

        return new HttpContextCurrentUser(accessor);
    }

    [Test]
    public void SignedInUser_ReportsSubAndSid()
    {
        Guid userId = Guid.CreateVersion7();
        Guid sessionId = Guid.CreateVersion7();
        ClaimsPrincipal principal = new(new ClaimsIdentity(
            [new Claim("sub", userId.ToString()), new Claim("sid", sessionId.ToString())],
            authenticationType: "Bearer"));

        HttpContextCurrentUser currentUser = CurrentUserFor(principal);

        Assert.Multiple(() =>
        {
            Assert.That(currentUser.IsAuthenticated, Is.True);
            Assert.That(currentUser.UserId, Is.EqualTo(userId));
            Assert.That(currentUser.SessionId, Is.EqualTo(sessionId));
        });
    }

    [Test]
    public void RoleIn_ReadsTheRoleOfThatAppOnly()
    {
        HttpContextCurrentUser currentUser = CurrentUserFor(SignedInWith(
            new Claim("role.hub", "Admin"), new Claim("role.conference", "Host")));

        Assert.Multiple(() =>
        {
            Assert.That(currentUser.RoleIn("hub"), Is.EqualTo("Admin"));
            Assert.That(currentUser.RoleIn("conference"), Is.EqualTo("Host"));
            Assert.That(currentUser.RoleIn("hymns"), Is.Null);
        });
    }

    [Test]
    public void RoleIn_ARoleWithoutAnAppDoesntCount() =>
        Assert.That(CurrentUserFor(SignedInWith(new Claim("role", "Admin"))).RoleIn("hub"), Is.Null);

    [Test]
    public void RoleIn_SignedOut_IsNull()
    {
        // A role claim on an unauthenticated identity (no authentication type) doesn't count.
        ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim("role.hub", "Admin")]));

        Assert.Multiple(() =>
        {
            Assert.That(CurrentUserFor(principal).RoleIn("hub"), Is.Null);
            Assert.That(CurrentUserFor(null).RoleIn("hub"), Is.Null);
        });
    }

    private static ClaimsPrincipal SignedInWith(params Claim[] claims) =>
        new(new ClaimsIdentity([new Claim("sub", Guid.CreateVersion7().ToString()), .. claims], authenticationType: "Bearer"));

    [Test]
    public void NoRequest_ReportsSystemIdentity()
    {
        HttpContextCurrentUser currentUser = CurrentUserFor(null);

        Assert.Multiple(() =>
        {
            Assert.That(currentUser.IsAuthenticated, Is.False);
            Assert.That(currentUser.UserId, Is.EqualTo(SystemIdentity.Id));
            Assert.That(currentUser.SessionId, Is.Null);
        });
    }

    [Test]
    public void AnonymousRequest_ReportsSystemIdentity()
    {
        HttpContextCurrentUser currentUser = CurrentUserFor(new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.Multiple(() =>
        {
            Assert.That(currentUser.IsAuthenticated, Is.False);
            Assert.That(currentUser.UserId, Is.EqualTo(SystemIdentity.Id));
        });
    }
}
