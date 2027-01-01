using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>User Story 5 end to end: a hub admin hands over a code to someone who forgot their password.</summary>
public class CreateResetCodeTests : HubAdminEndpointsTestBase
{
    private const string NewPassword = "a whole new password";
    private Guid _anaId;

    [SetUp]
    public async Task SetUpAsync() => _anaId = await Factory.SeedUserAsync("ana", Password, ("conference", "Host"));

    private Task<HttpResponseMessage> ResetAsync(string? code) =>
        Anonymous.PostAsJsonAsync("/api/identity/auth/reset-password", new { code, newPassword = NewPassword });

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await BodyAsync(response)).GetProperty("code").GetString();

    [Test]
    public async Task TheCode_SetsANewPassword_Once()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        using HttpResponseMessage response = await CreateResetCodeAsync(_anaId);
        JsonElement body = await BodyAsync(response);

        using HttpResponseMessage reset = await ResetAsync(await CodeAsync(response));
        using HttpResponseMessage again = await ResetAsync(await CodeAsync(response));
        using HttpResponseMessage login = await TryLoginAsync("ana", NewPassword);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(
                body.GetProperty("expiresAt").GetDateTimeOffset(),
                Is.EqualTo(before.AddMinutes(30)).Within(TimeSpan.FromMinutes(1)));
            Assert.That(reset.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
        await AssertProblemAsync(again, HttpStatusCode.BadRequest, "Auth.InvalidResetCode");
    }

    [Test]
    public async Task TheAnswer_MayNotBeStoredOnTheWay()
    {
        using HttpResponseMessage response = await CreateResetCodeAsync(_anaId);

        Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
    }

    [Test]
    public async Task ANewCode_CancelsTheOlderOne()
    {
        using HttpResponseMessage first = await CreateResetCodeAsync(_anaId);
        using HttpResponseMessage second = await CreateResetCodeAsync(_anaId);

        using HttpResponseMessage withFirst = await ResetAsync(await CodeAsync(first));
        using HttpResponseMessage withSecond = await ResetAsync(await CodeAsync(second));

        await AssertProblemAsync(withFirst, HttpStatusCode.BadRequest, "Auth.InvalidResetCode");
        Assert.That(withSecond.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    [Test]
    public async Task TurningTheAccountOff_CancelsTheCode_AlsoAfterTurningItOn()
    {
        using HttpResponseMessage response = await CreateResetCodeAsync(_anaId);
        using HttpResponseMessage off = await SetActiveAsync(_anaId, false);
        using HttpResponseMessage whileOff = await ResetAsync(await CodeAsync(response));
        using HttpResponseMessage on = await SetActiveAsync(_anaId, true);
        using HttpResponseMessage afterwards = await ResetAsync(await CodeAsync(response));

        await AssertProblemAsync(whileOff, HttpStatusCode.BadRequest, "Auth.InvalidResetCode");
        await AssertProblemAsync(afterwards, HttpStatusCode.BadRequest, "Auth.InvalidResetCode");
    }

    [Test]
    public async Task UnknownAccount_Returns404()
    {
        using HttpResponseMessage response = await CreateResetCodeAsync(Guid.NewGuid());

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Accounts.NotFound");
    }

    [Test]
    public async Task AccountThatIsOff_Returns409()
    {
        await Factory.TurnOffAsync(_anaId);

        using HttpResponseMessage response = await CreateResetCodeAsync(_anaId);

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Accounts.TurnedOff");
    }
}
