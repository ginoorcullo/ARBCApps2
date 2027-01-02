using Conference.Api.Services;
using Microsoft.AspNetCore.Http;

namespace Conference.IntegrationTests.Api;

/// <summary>Which token is passed on to identity: only the one from the request's own <c>Authorization</c> header.</summary>
public class HttpContextCallerAccessTokenTests
{
    private static string? TokenFor(string? authorization)
    {
        DefaultHttpContext context = new();
        if (authorization is not null)
        {
            context.Request.Headers.Authorization = authorization;
        }

        return new HttpContextCallerAccessToken(new HttpContextAccessor { HttpContext = context }).Value;
    }

    [TestCase("Bearer abc.def.ghi")]
    [TestCase("bearer abc.def.ghi")]
    public void BearerHeader_GivesItsToken(string authorization) =>
        Assert.That(TokenFor(authorization), Is.EqualTo("abc.def.ghi"));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Bearer")]
    [TestCase("Basic abc.def.ghi")]
    public void AnythingElse_GivesNone(string? authorization) =>
        Assert.That(TokenFor(authorization), Is.Null);

    [Test]
    public void NoRequest_GivesNone() =>
        Assert.That(new HttpContextCallerAccessToken(new HttpContextAccessor()).Value, Is.Null);
}
