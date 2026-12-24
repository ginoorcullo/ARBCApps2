using Conference.Api.Contracts.Live;
using Conference.Application.Abstractions;
using Conference.Application.Questions;
using Microsoft.AspNetCore.SignalR;

namespace Conference.Api.Hubs;

/// <summary>
/// Sends saved changes to the screens that use them (feature 014, research R3): pool changes to host screens only,
/// queue and display switch changes to host screens and display windows (spec FR-006).
/// </summary>
/// <param name="hub">The questions hub's context.</param>
/// <param name="logger">Logs a failed send.</param>
public sealed class HubQuestionsChangedNotifier(
    IHubContext<QuestionsHub, IQuestionsClient> hub,
    ILogger<HubQuestionsChangedNotifier> logger) : IQuestionsChangedNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(QuestionsChange change, CancellationToken cancellationToken)
    {
        // The caller's token is ignored on purpose: the change is already saved, so the signal must go even if the
        // caller has gone (a guest closing the page right after the 201). Plan, Complexity Tracking.
        QuestionsChangedMessage message = QuestionsChangedMessage.From(change);
        IQuestionsClient clients = change.Area == QuestionsChangeArea.Pool
            ? hub.Clients.Group(LiveUpdatesSetup.HostsGroup)
            : hub.Clients.Groups(LiveUpdatesSetup.HostsGroup, LiveUpdatesSetup.DisplayGroup);

        try
        {
            await clients.QuestionsChanged(message);
        }
        catch (Exception exception)
        {
            // Never fail the request over a signal: screens catch up on reconnecting and every 10 minutes (FR-010).
            logger.LogWarning(exception, "Could not send the {Area} change to open screens", message.Area);
        }
    }
}
