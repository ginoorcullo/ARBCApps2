using Conference.Api.Contracts.Live;
using Conference.Api.Hubs;
using Conference.Application.Questions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conference.IntegrationTests.Api.Hubs;

/// <summary>A failed send never fails the request that saved the change (feature 014, research R3).</summary>
[TestFixture]
public sealed class HubQuestionsChangedNotifierTests
{
    [Test]
    public void FailingSend_IsSwallowed()
    {
        HubQuestionsChangedNotifier notifier = new(new ThrowingHubContext(), NullLogger<HubQuestionsChangedNotifier>.Instance);

        Assert.That(async () => await notifier.NotifyAsync(QuestionsChange.Queue, CancellationToken.None), Throws.Nothing);
    }

    private sealed class ThrowingHubContext : IHubContext<QuestionsHub, IQuestionsClient>
    {
        public IHubClients<IQuestionsClient> Clients { get; } = new ThrowingClients();

        public IGroupManager Groups => throw new NotSupportedException();
    }

    private sealed class ThrowingClients : IHubClients<IQuestionsClient>
    {
        private static readonly IQuestionsClient Throwing = new ThrowingClient();

        public IQuestionsClient All => Throwing;

        public IQuestionsClient AllExcept(IReadOnlyList<string> excludedConnectionIds) => Throwing;

        public IQuestionsClient Client(string connectionId) => Throwing;

        public IQuestionsClient Clients(IReadOnlyList<string> connectionIds) => Throwing;

        public IQuestionsClient Group(string groupName) => Throwing;

        public IQuestionsClient GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Throwing;

        public IQuestionsClient Groups(IReadOnlyList<string> groupNames) => Throwing;

        public IQuestionsClient User(string userId) => Throwing;

        public IQuestionsClient Users(IReadOnlyList<string> userIds) => Throwing;
    }

    private sealed class ThrowingClient : IQuestionsClient
    {
        public Task QuestionsChanged(QuestionsChangedMessage message) => throw new InvalidOperationException("send failed");
    }
}
