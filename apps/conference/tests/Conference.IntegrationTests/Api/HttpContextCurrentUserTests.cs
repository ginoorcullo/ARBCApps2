using System.Security.Claims;
using Conference.Api.Services;
using Conference.Domain.Common;
using Conference.Domain.References;
using Microsoft.AspNetCore.Http;

namespace Conference.IntegrationTests.Api;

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

    [TestCase("Admin", AccessId.Admin)]
    [TestCase("Host", AccessId.Host)]
    [TestCase("CoHost", AccessId.CoHost)]
    [TestCase("Speaker", AccessId.Speaker)]
    [TestCase("Guest", AccessId.Guest)]
    public void RoleClaim_GivesItsAccessLevel(string role, AccessId expected) =>
        Assert.That(CurrentUserFor(SignedInWithRole(role)).AccessLevel, Is.EqualTo(expected));

    // Only exact enum names count: a number, another letter case or the display name must not pick a level (R5).
    [TestCase("2")]
    [TestCase("4")]
    [TestCase("cohost")]
    [TestCase("Co-Host")]
    [TestCase("")]
    public void UnknownRole_GivesNoAccessLevel(string role) =>
        Assert.That(CurrentUserFor(SignedInWithRole(role)).AccessLevel, Is.Null);

    [Test]
    public void NoRoleClaim_GivesNoAccessLevel() =>
        Assert.That(CurrentUserFor(SignedInWithRole(null)).AccessLevel, Is.Null);

    [Test]
    public void SignedOut_GivesNoAccessLevel()
    {
        // A role claim on an unauthenticated identity (no authentication type) doesn't count.
        ClaimsPrincipal principal = new(new ClaimsIdentity([new Claim("role", "Admin")]));

        Assert.Multiple(() =>
        {
            Assert.That(CurrentUserFor(principal).AccessLevel, Is.Null);
            Assert.That(CurrentUserFor(null).AccessLevel, Is.Null);
        });
    }

    private static ClaimsPrincipal SignedInWithRole(string? role)
    {
        List<Claim> claims = [new Claim("sub", Guid.CreateVersion7().ToString())];
        if (role is not null)
        {
            claims.Add(new Claim("role", role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Bearer"));
    }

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
