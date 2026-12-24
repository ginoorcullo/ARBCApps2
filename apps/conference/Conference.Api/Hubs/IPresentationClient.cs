using Conference.Api.Contracts.Live;

namespace Conference.Api.Hubs;

/// <summary>What the presentation hub calls on its clients (feature 016, contracts/presentation-hub.md).</summary>
public interface IPresentationClient
{
    /// <summary>The screen state changed, or a presentation was added, replaced, removed or swept.</summary>
    /// <param name="message">The screen state.</param>
    /// <returns>A task that completes when the message is sent.</returns>
    Task PresentationChanged(PresentationChangedMessage message);
}
