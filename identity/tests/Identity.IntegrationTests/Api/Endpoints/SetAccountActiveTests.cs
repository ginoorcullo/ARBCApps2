using System.Net;
using System.Text.Json;

namespace Identity.IntegrationTests.Api.Endpoints;

/// <summary>User Story 3 end to end: a hub admin turns an account off, and on again.</summary>
public class SetAccountActiveTests : HubAdminEndpointsTestBase
{
    private Guid _anaId;

    [SetUp]
    public async Task SetUpAsync() => _anaId = await Factory.SeedUserAsync("ana", Password, ("conference", "Host"));

    [Test]
    public async Task ATurnedOffAccount_CantSignInOrRenew()
    {
        TestTokens session = await EndpointsApiFactory.LoginAsync(Anonymous, "ana", Password);

        using HttpResponseMessage response = await SetActiveAsync(_anaId, false);
        using HttpResponseMessage login = await TryLoginAsync("ana");
        using HttpResponseMessage renewal = await RenewAsync(session.RefreshToken);

        JsonElement account = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(account.GetProperty("isActive").GetBoolean(), Is.False);
            Assert.That(RolesOf(account), Is.EquivalentTo(new Dictionary<string, string> { ["conference"] = "Host" }));
        });
        await AssertProblemAsync(login, HttpStatusCode.Unauthorized, "Auth.InvalidCredentials");
        await AssertProblemAsync(renewal, HttpStatusCode.Unauthorized, "Auth.InvalidRefreshToken");
    }

    [Test]
    public async Task TurnedOnAgain_TheyHaveTheSameRoles_ButTheOldSessionStaysEnded()
    {
        TestTokens session = await EndpointsApiFactory.LoginAsync(Anonymous, "ana", Password);
        using HttpResponseMessage off = await SetActiveAsync(_anaId, false);

        using HttpResponseMessage on = await SetActiveAsync(_anaId, true);
        using HttpResponseMessage renewal = await RenewAsync(session.RefreshToken);
        using HttpResponseMessage login = await TryLoginAsync("ana");

        Dictionary<string, string> tokenRoles = await TokenRolesAsync(login);
        Assert.Multiple(() =>
        {
            Assert.That(on.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(tokenRoles, Is.EquivalentTo(new Dictionary<string, string> { ["role.conference"] = "Host" }));
        });
        await AssertProblemAsync(renewal, HttpStatusCode.Unauthorized, "Auth.InvalidRefreshToken");
    }

    [Test]
    public async Task TurningItOffTwice_Succeeds()
    {
        using HttpResponseMessage first = await SetActiveAsync(_anaId, false);
        using HttpResponseMessage second = await SetActiveAsync(_anaId, false);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task UnknownAccount_Returns404()
    {
        using HttpResponseMessage response = await SetActiveAsync(Guid.NewGuid(), false);

        await AssertProblemAsync(response, HttpStatusCode.NotFound, "Accounts.NotFound");
    }

    [Test]
    public async Task WithoutAValue_Returns400_AndTheAccountStaysOn()
    {
        using HttpResponseMessage response = await SetActiveAsync(_anaId, null);
        using HttpResponseMessage login = await TryLoginAsync("ana");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Validation.Failed");
        JsonElement body = await BodyAsync(response);
        Assert.Multiple(() =>
        {
            Assert.That(body.GetProperty("errors").TryGetProperty("isActive", out _), Is.True);
            Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [Test]
    public async Task TheLastHubAdmin_CantTurnThemselvesOff_AlsoWhenAnotherOneIsOff()
    {
        Guid secondId = await Factory.SeedUserAsync("second", Password, ("hub", "Admin"));
        using HttpResponseMessage second = await SetActiveAsync(secondId, false);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        using HttpResponseMessage response = await SetActiveAsync(BossId, false);
        using HttpResponseMessage login = await TryLoginAsync("boss");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "Accounts.LastHubAdmin");
        Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ThePersonRenewsAtTheSameMoment_NothingIsSaved_AndTryingAgainEndsTheNewSessionToo()
    {
        TestTokens session = await EndpointsApiFactory.LoginAsync(Anonymous, "ana", Password);
        string renewedToken = string.Empty;
        BeforeNextSave = async () =>
        {
            using HttpResponseMessage renewal = await RenewAsync(session.RefreshToken);
            renewedToken = (await BodyAsync(renewal)).GetProperty("refreshToken").GetString() ?? string.Empty;
        };

        using HttpResponseMessage first = await SetActiveAsync(_anaId, false);
        using HttpResponseMessage loginBetween = await TryLoginAsync("ana");
        using HttpResponseMessage retry = await SetActiveAsync(_anaId, false);
        using HttpResponseMessage renewalAfter = await RenewAsync(renewedToken);

        await AssertProblemAsync(first, HttpStatusCode.Conflict, "Accounts.ChangedByOthers");
        Assert.Multiple(() =>
        {
            Assert.That(renewedToken, Is.Not.Empty);
            Assert.That(loginBetween.StatusCode, Is.EqualTo(HttpStatusCode.OK), "The account is off only when its sessions are ended too.");
            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
        await AssertProblemAsync(renewalAfter, HttpStatusCode.Unauthorized, "Auth.InvalidRefreshToken");
    }
}
