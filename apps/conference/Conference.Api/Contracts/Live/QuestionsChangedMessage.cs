using Conference.Application.Questions;

namespace Conference.Api.Contracts.Live;

/// <summary>
/// The <c>questionsChanged</c> signal as it goes on the wire (feature 014, contracts/questions-hub.md). It names what
/// changed and nothing else: no question text, asker, church, id, position or version (spec FR-004, SC-008).
/// </summary>
/// <param name="Area"><c>"pool"</c>, <c>"queue"</c> or <c>"display"</c>.</param>
/// <param name="IsDisplayLive">The switch after the change, for <c>"display"</c> only; otherwise <see langword="null"/>.</param>
public sealed record QuestionsChangedMessage(string Area, bool? IsDisplayLive)
{
    /// <summary>Maps a change to the message. A string, not the enum, so the wire format doesn't depend on SignalR's enum settings.</summary>
    /// <param name="change">The change.</param>
    /// <returns>The message.</returns>
    public static QuestionsChangedMessage From(QuestionsChange change) => new(AreaName(change.Area), change.IsDisplayLive);

    private static string AreaName(QuestionsChangeArea area) => area switch
    {
        QuestionsChangeArea.Pool => "pool",
        QuestionsChangeArea.Queue => "queue",
        QuestionsChangeArea.Display => "display",
        _ => throw new ArgumentOutOfRangeException(nameof(area), area, "A new area needs a wire name."),
    };
}
