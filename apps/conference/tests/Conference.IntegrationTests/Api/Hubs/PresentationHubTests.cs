using System.Text.Json;
using Conference.Api.Hubs;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.References;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api.Hubs;

/// <summary>
/// The presentation hub without a database (feature 016, contracts/presentation-hub.md): who may connect, which
/// origins, and the message's exact shape.
/// </summary>
[TestFixture]
public sealed class PresentationHubTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private ApiFactory factory = null!; // set in SetUp, before every test

    [SetUp]
    public void SetUp() => factory = new ApiFactory();

    [TearDown]
    public void TearDown() => factory.Dispose();

    private HubTestClient Client(string? token, string? origin = null) => HubTestClient.Create(
        factory,
        token,
        screen: "present",
        origin: origin,
        hubPath: PresentationLiveSetup.HubPath,
        methodName: nameof(IPresentationClient.PresentationChanged));

    [Test]
    public async Task NoToken_IsRefused()
    {
        // The clients depend on this address (specs/001-move-to-hub, contracts/http-api.md).
        Assert.That(PresentationLiveSetup.HubPath, Is.EqualTo("/hubs/conference/presentation"));

        await using HubTestClient client = Client(null);

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("401"));
    }

    [TestCase(AccessId.Guest)]
    [TestCase(AccessId.CoHost)]
    [TestCase(AccessId.Host)]
    public async Task NonPresenterToken_IsForbidden(AccessId accessId)
    {
        await using HubTestClient client = Client(HubTestClient.IssueToken(factory, accessId));

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("403"));
    }

    [TestCase(AccessId.Speaker)]
    [TestCase(AccessId.Admin)]
    public async Task PresenterToken_Connects(AccessId accessId)
    {
        await using HubTestClient client = Client(HubTestClient.IssueToken(factory, accessId));

        await client.Connection.StartAsync();

        Assert.That(client.Connection.State, Is.EqualTo(HubConnectionState.Connected));
    }

    [Test]
    public async Task OriginOutsideTheAllowList_IsForbidden()
    {
        await using HubTestClient client = Client(HubTestClient.IssueToken(factory, AccessId.Speaker), "https://evil.example.test");

        Assert.That(async () => await client.Connection.StartAsync(), Throws.Exception.With.Message.Contains("403"));
    }

    [Test]
    public async Task Message_CarriesTheScreenState_WithExactlyTheseNames()
    {
        await using HubTestClient client = Client(HubTestClient.IssueToken(factory, AccessId.Speaker));
        await client.Connection.StartAsync();
        IPresentationChangedNotifier notifier = factory.Services.GetRequiredService<IPresentationChangedNotifier>();
        Guid instance = Guid.NewGuid();
        Guid presentation = Guid.NewGuid();
        Guid owner = Guid.NewGuid();

        // No groups here, so a message sent right after the handshake can still arrive before the connection is
        // ready to receive; send until one arrives.
        DateTime giveUpAt = DateTime.UtcNow.Add(Wait);
        while (client.Received.Count == 0 && DateTime.UtcNow < giveUpAt)
        {
            await notifier.NotifyAsync(new ScreenSnapshot(instance, 7, 2, new OnScreenDto(presentation, owner, "Maria Santos", 5, 27)), CancellationToken.None);
            await client.WaitForMessageAsync(TimeSpan.FromMilliseconds(200));
        }

        JsonElement payload = client.Received.First();
        JsonElement current = payload.GetProperty("current");

        Assert.Multiple(() =>
        {
            Assert.That(Names(payload), Is.EqualTo(new[] { "current", "instanceId", "libraryRevision", "revision" }));
            Assert.That(Names(current), Is.EqualTo(new[] { "ownerId", "ownerName", "pageCount", "pageNumber", "presentationId" }));
            Assert.That(payload.GetProperty("instanceId").GetGuid(), Is.EqualTo(instance));
            Assert.That(payload.GetProperty("revision").GetInt64(), Is.EqualTo(7));
            Assert.That(current.GetProperty("pageNumber").GetInt32(), Is.EqualTo(5));
            Assert.That(current.GetProperty("ownerName").GetString(), Is.EqualTo("Maria Santos"));
        });
    }

    [Test]
    public async Task NothingOnScreen_SendsANullCurrent()
    {
        await using HubTestClient client = Client(HubTestClient.IssueToken(factory, AccessId.Admin));
        await client.Connection.StartAsync();
        IPresentationChangedNotifier notifier = factory.Services.GetRequiredService<IPresentationChangedNotifier>();

        DateTime giveUpAt = DateTime.UtcNow.Add(Wait);
        while (client.Received.Count == 0 && DateTime.UtcNow < giveUpAt)
        {
            await notifier.NotifyAsync(new ScreenSnapshot(Guid.NewGuid(), 1, 0, null), CancellationToken.None);
            await client.WaitForMessageAsync(TimeSpan.FromMilliseconds(200));
        }

        Assert.That(client.Received.First().GetProperty("current").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    private static string[] Names(JsonElement element) => element.EnumerateObject().Select(property => property.Name).Order().ToArray();
}
