using Conference.Application.Display;

namespace Conference.Api.Contracts.Display;

/// <summary>What the display screen shows: text and asker only (contracts/questions-api.md), plus the switch's position.</summary>
/// <param name="IsShowing">Whether a question is on screen.</param>
/// <param name="IsLive">Whether the display switch is Live; tells "Off" from "Live with an empty queue" (feature 009).</param>
/// <param name="Question">The question text, or <see langword="null"/> when nothing is showing.</param>
/// <param name="AskedBy">The asker's name; <see langword="null"/> when anonymous or nothing is showing.</param>
public sealed record DisplayResponse(bool IsShowing, bool IsLive, string? Question, string? AskedBy)
{
    /// <summary>Maps the Application DTO to the response.</summary>
    /// <param name="dto">The DTO.</param>
    /// <returns>The response.</returns>
    public static DisplayResponse From(DisplayDto dto) => new(dto.IsShowing, dto.IsLive, dto.Question, dto.AskedBy);
}
