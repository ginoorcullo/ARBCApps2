using Conference.Api.Contracts.Live;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Microsoft.AspNetCore.SignalR;

namespace Conference.Api.Hubs;

/// <summary>Sends the screen state to every presentation screen and Speaker page (feature 016, research R6).</summary>
/// <param name="hub">The presentation hub's context.</param>
/// <param name="logger">Logs a failed send.</param>
public sealed class HubPresentationChangedNotifier(
    IHubContext<PresentationHub, IPresentationClient> hub,
    ILogger<HubPresentationChangedNotifier> logger) : IPresentationChangedNotifier
{
    /// <inheritdoc />
    public async Task NotifyAsync(ScreenSnapshot snapshot, CancellationToken cancellationToken)
    {
        // The caller's token is ignored on purpose: the change is already made, so the message must go even if the
        // caller has gone (as HubQuestionsChangedNotifier, feature 014 plan, Complexity Tracking).
        try
        {
            await hub.Clients.All.PresentationChanged(PresentationChangedMessage.From(snapshot));
        }
        catch (Exception exception)
        {
            // Never fail the request over a message: screens catch up on reconnecting and when polling (FR-019).
            logger.LogWarning(exception, "Could not send the presentation change to open screens");
        }
    }
}
