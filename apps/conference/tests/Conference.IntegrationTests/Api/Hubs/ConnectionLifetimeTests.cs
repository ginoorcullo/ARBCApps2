using Conference.Api.Hubs;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conference.IntegrationTests.Api.Hubs;

/// <summary>
/// A live connection lasts as long as its access token. Otherwise someone whose account was turned off would keep getting
/// messages for as long as their browser stays open.
/// </summary>
[TestFixture]
public sealed class ConnectionLifetimeTests
{
    // Long enough to connect with, and short enough to wait for. A token's end time has whole seconds only.
    private static readonly TimeSpan ShortLife = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(15);

    private ApiFactory _factory = null!; // Assigned in SetUp before each test.

    [SetUp]
    public void SetUp()
    {
        _factory = new ApiFactory();
        // Starts the API now, so the short token's time isn't spent on that.
        _ = _factory.Server;
    }

    [TearDown]
    public void TearDown() => _factory.Dispose();

    [TestCase(LiveUpdatesSetup.HubPath, "Host")]
    [TestCase(PresentationLiveSetup.HubPath, "Speaker")]
    public async Task Connection_ClosesWithItsToken_AndANewTokenConnectsAgain(string hubPath, string role)
    {
        await using HubTestClient longer = Client(hubPath, TestHubTokens.Issue(role));
        await using HubTestClient shorter = Client(hubPath, TestHubTokens.Issue(role, validFor: ShortLife));
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        shorter.Connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await longer.Connection.StartAsync();
        await shorter.Connection.StartAsync();
        Assert.That(shorter.Connection.State, Is.EqualTo(HubConnectionState.Connected), "it must first be open");

        bool closedInTime = await Task.WhenAny(closed.Task, Task.Delay(GiveUp)) == closed.Task;
        await using HubTestClient renewed = Client(hubPath, TestHubTokens.Issue(role));
        await renewed.Connection.StartAsync();

        Assert.Multiple(() =>
        {
            Assert.That(closedInTime, Is.True, "the connection outlived its token");
            Assert.That(longer.Connection.State, Is.EqualTo(HubConnectionState.Connected), "a token that is still valid keeps its connection");
            Assert.That(renewed.Connection.State, Is.EqualTo(HubConnectionState.Connected));
        });
    }

    private HubTestClient Client(string hubPath, string token) => HubTestClient.Create(_factory, token, hubPath: hubPath);
}
