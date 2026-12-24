using System.Collections.Concurrent;
using System.Text.Json;
using Conference.Api.Hubs;
using Conference.Application.Abstractions;
using Conference.Domain.References;
using Conference.Domain.Users;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Conference.IntegrationTests.Api.Hubs;

/// <summary>
/// A SignalR client connected to the in-memory test server the way the browser connects (feature 014): WebSockets
/// only, no negotiation, the token in <c>?access_token=</c>. Records every payload of one message as raw JSON, so tests
/// can check the property names. The questions hub by default; the presentation hub too (feature 016).
/// </summary>
public sealed class HubTestClient : IAsyncDisposable
{
    private readonly ConcurrentQueue<JsonElement> received = new();
    private readonly SemaphoreSlim arrived = new(0);

    private HubTestClient(HubConnection connection, string methodName)
    {
        Connection = connection;
        // The .NET client matches method names case-sensitively (the browser's lowercases both sides), so this uses
        // the server's name exactly, e.g. IQuestionsClient.QuestionsChanged.
        Connection.On<JsonElement>(methodName, payload =>
        {
            received.Enqueue(payload.Clone());
            arrived.Release();
        });
    }

    /// <summary>The underlying connection.</summary>
    public HubConnection Connection { get; }

    /// <summary>The payloads received so far, in order.</summary>
    public IReadOnlyList<JsonElement> Received => received.ToArray();

    /// <summary>Issues an access token without a database, through the API's own issuer.</summary>
    /// <param name="factory">The running API.</param>
    /// <param name="accessId">The access level in the token.</param>
    /// <returns>The signed token.</returns>
    public static string IssueToken<TEntryPoint>(WebApplicationFactory<TEntryPoint> factory, AccessId accessId)
        where TEntryPoint : class
    {
        IAccessTokenIssuer issuer = factory.Services.GetRequiredService<IAccessTokenIssuer>();
        string username = $"hub-{accessId.ToString().ToLowerInvariant()}";
        User user = User.Create(username, "Tester", $"{username}@example.com", username, accessId, "not-a-real-hash").Value;
        return issuer.Issue(user, Guid.NewGuid()).Value;
    }

    /// <summary>Builds a client; call <see cref="HubConnection.StartAsync(CancellationToken)"/> on <see cref="Connection"/>.</summary>
    /// <param name="factory">The running API.</param>
    /// <param name="accessToken">The token for <c>?access_token=</c>, or null for none.</param>
    /// <param name="screen">The <c>screen</c> query value, or null for none.</param>
    /// <param name="origin">The <c>Origin</c> header, or null for none (a non-browser client).</param>
    /// <param name="hubPath">The hub's path; the questions hub by default.</param>
    /// <param name="methodName">The message to record; <c>QuestionsChanged</c> by default.</param>
    /// <returns>The client.</returns>
    public static HubTestClient Create<TEntryPoint>(
        WebApplicationFactory<TEntryPoint> factory,
        string? accessToken,
        string? screen = "host",
        string? origin = null,
        string hubPath = LiveUpdatesSetup.HubPath,
        string methodName = nameof(IQuestionsClient.QuestionsChanged))
        where TEntryPoint : class
    {
        TestServer server = factory.Server;
        string query = string.Join('&', new[]
        {
            screen is null ? null : $"{LiveUpdatesSetup.ScreenQueryKey}={Uri.EscapeDataString(screen)}",
            accessToken is null ? null : $"{LiveUpdatesSetup.AccessTokenQueryKey}={Uri.EscapeDataString(accessToken)}",
        }.Where(part => part is not null));
        Uri hubUri = new(server.BaseAddress, hubPath.TrimStart('/') + (query.Length == 0 ? string.Empty : "?" + query));

        HubConnection connection = new HubConnectionBuilder()
            .WithUrl(hubUri, options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                // Connect through the test server, with the URL as built above: like the browser, the token travels in
                // the query string, never in a header.
                options.WebSocketFactory = async (_, cancellationToken) =>
                {
                    WebSocketClient client = server.CreateWebSocketClient();
                    if (origin is not null)
                    {
                        client.ConfigureRequest = request => request.Headers.Origin = origin;
                    }

                    return await client.ConnectAsync(new UriBuilder(hubUri) { Scheme = "ws" }.Uri, cancellationToken);
                };
            })
            .Build();

        return new HubTestClient(connection, methodName);
    }

    /// <summary>
    /// Waits until every client has joined its group. The handshake (so <c>StartAsync</c>) completes slightly before
    /// the hub's <c>OnConnectedAsync</c> adds the connection to its group, so a signal sent at once can be missed.
    /// Sends queue changes, which reach both groups, until each client has one, then forgets them.
    /// </summary>
    /// <param name="notifier">The API's notifier.</param>
    /// <param name="clients">The connected clients.</param>
    /// <returns>A task that completes when every client receives signals.</returns>
    public static async Task WaitUntilJoinedAsync(IQuestionsChangedNotifier notifier, params HubTestClient[] clients)
    {
        DateTime giveUpAt = DateTime.UtcNow.AddSeconds(5);
        while (clients.Any(client => client.received.IsEmpty))
        {
            if (DateTime.UtcNow > giveUpAt)
            {
                Assert.Fail("A hub client never joined its group.");
            }

            await notifier.NotifyAsync(Application.Questions.QuestionsChange.Queue, CancellationToken.None);
            await Task.Delay(50);
        }

        // Let stragglers from the loop arrive, then start clean.
        await Task.Delay(200);
        foreach (HubTestClient client in clients)
        {
            client.Reset();
        }
    }

    /// <summary>Forgets every payload received so far.</summary>
    public void Reset()
    {
        received.Clear();
        while (arrived.Wait(0))
        {
        }
    }

    /// <summary>Waits for the next payload.</summary>
    /// <param name="timeout">How long to wait.</param>
    /// <returns>Whether one arrived in time.</returns>
    public Task<bool> WaitForMessageAsync(TimeSpan timeout) => arrived.WaitAsync(timeout);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Connection.DisposeAsync();
        arrived.Dispose();
    }
}
