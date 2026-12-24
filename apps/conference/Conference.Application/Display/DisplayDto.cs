namespace Conference.Application.Display;

/// <summary>What the display screen shows: text and asker only (FR-023), plus the switch's position.</summary>
/// <param name="IsShowing">Whether a question is on screen (switch live and the queue not empty). Implies <paramref name="IsLive"/>.</param>
/// <param name="IsLive">
/// Whether the display switch is Live. It is about the switch, not a question: with <paramref name="IsShowing"/>
/// false, it tells "Off" apart from "Live with an empty queue" (feature 009, research R2).
/// </param>
/// <param name="Question">The question text, or <see langword="null"/> when nothing is showing.</param>
/// <param name="AskedBy">The asker's name; <see langword="null"/> when anonymous or nothing is showing.</param>
public sealed record DisplayDto(bool IsShowing, bool IsLive, string? Question, string? AskedBy)
{
    /// <summary>Nothing on screen: the display is off, or it is Live and the queue is empty.</summary>
    /// <param name="isLive">The switch's position.</param>
    /// <returns>A DTO with no question data.</returns>
    public static DisplayDto NotShowing(bool isLive) => new(false, isLive, null, null);
}
