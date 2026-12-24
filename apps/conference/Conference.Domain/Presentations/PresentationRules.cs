namespace Conference.Domain.Presentations;

/// <summary>Who may act on which presentation (feature 016, data-model.md "Who may do what").</summary>
public static class PresentationRules
{
    /// <summary>
    /// Whether the caller may show, turn, stop or remove <paramref name="presentation"/>: any Admin, or the Speaker who
    /// owns it.
    /// </summary>
    /// <param name="presentation">The presentation.</param>
    /// <param name="caller">Who is asking.</param>
    /// <returns><see langword="true"/> when allowed.</returns>
    public static bool CanControl(Presentation presentation, PresentationCaller caller) =>
        caller.IsAdmin || (caller.IsSpeaker && presentation.OwnerId == caller.UserId);

    /// <summary>
    /// Whether the caller may read <paramref name="presentation"/>'s pages: those who may control it, and any Speaker
    /// while it's the one on screen (a Speaker may open the presentation screen).
    /// </summary>
    /// <param name="presentation">The presentation.</param>
    /// <param name="current">What's on screen, if anything.</param>
    /// <param name="caller">Who is asking.</param>
    /// <returns><see langword="true"/> when allowed.</returns>
    public static bool CanReadPages(Presentation presentation, OnScreen? current, PresentationCaller caller) =>
        CanControl(presentation, caller) || (caller.IsSpeaker && current?.PresentationId == presentation.Id);
}
