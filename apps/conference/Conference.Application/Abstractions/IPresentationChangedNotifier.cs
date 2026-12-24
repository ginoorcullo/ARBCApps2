using Conference.Application.Presentations;

namespace Conference.Application.Abstractions;

/// <summary>
/// Tells open presentation screens and Speaker pages about a change (feature 016, research R6). Called only after the
/// store accepted a change, never on a refusal.
/// </summary>
public interface IPresentationChangedNotifier
{
    /// <summary>Sends the screen state to every open screen. Never throws.</summary>
    /// <param name="snapshot">The screen state after the change.</param>
    /// <param name="cancellationToken">The caller's token; an implementation may ignore it, because the change is already made.</param>
    /// <returns>A task that completes when the message is handed over.</returns>
    Task NotifyAsync(ScreenSnapshot snapshot, CancellationToken cancellationToken);
}
