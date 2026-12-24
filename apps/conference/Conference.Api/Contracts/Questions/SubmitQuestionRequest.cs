using Conference.Application.Questions.SubmitQuestion;

namespace Conference.Api.Contracts.Questions;

/// <summary>Body of <c>POST /api/conference/questions</c>.</summary>
/// <param name="Question">The question text.</param>
/// <param name="AskedBy">The asker's name; optional, blank means anonymous.</param>
/// <param name="Church">The guest's church; optional, blank means none (feature 013).</param>
/// <remarks>
/// Nullable so a missing field reaches the validator, which answers in the contract's format, instead of being
/// refused by <c>[ApiController]</c> first (CLAUDE.md, Gotchas).
/// </remarks>
public sealed record SubmitQuestionRequest(string? Question, string? AskedBy, string? Church)
{
    /// <summary>Turns the request into its command. A missing question becomes empty, so the validator reports it.</summary>
    /// <returns>The command.</returns>
    public SubmitQuestionCommand ToCommand() => new(Question ?? string.Empty, AskedBy, Church);
}
