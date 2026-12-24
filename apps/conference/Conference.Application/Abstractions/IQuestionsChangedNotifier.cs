using Conference.Application.Questions;

namespace Conference.Application.Abstractions;

/// <summary>
/// Tells open screens that the pool, the queue or the display switch changed (feature 014, research R3). The API
/// implements it with SignalR; this layer only names what it needs.
/// </summary>
/// <remarks>
/// Contract: called only after a successful save; never throws; may finish before clients receive the signal.
/// A lost signal is acceptable, because screens also read on reconnecting and every 10 minutes (spec FR-010).
/// </remarks>
public interface IQuestionsChangedNotifier
{
    /// <summary>Sends the change to the screens that use it.</summary>
    /// <param name="change">What changed.</param>
    /// <param name="cancellationToken">The caller's token. Implementations may ignore it, since the change is saved.</param>
    /// <returns>A task that completes when the signal is handed over.</returns>
    Task NotifyAsync(QuestionsChange change, CancellationToken cancellationToken);
}
