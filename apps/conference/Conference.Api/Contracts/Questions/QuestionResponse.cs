using Conference.Application.Questions;

namespace Conference.Api.Contracts.Questions;

/// <summary>A question in a response (contracts/questions-api.md). Never contains audit fields or user data.</summary>
/// <param name="Id">The question id.</param>
/// <param name="Question">The text.</param>
/// <param name="AskedBy">The asker's name, or <see langword="null"/> for an anonymous question.</param>
/// <param name="Church">The guest's church, or <see langword="null"/> (feature 013).</param>
/// <param name="Status"><c>Waiting</c>, <c>InQueue</c>, <c>Done</c> or <c>Rejected</c>.</param>
/// <param name="SubmittedAt">When it was submitted, in UTC.</param>
/// <param name="Position">The queue position while In Queue; otherwise <see langword="null"/>.</param>
public sealed record QuestionResponse(int Id, string Question, string? AskedBy, string? Church, string Status, DateTime SubmittedAt, int? Position)
{
    /// <summary>Maps the Application DTO to the response.</summary>
    /// <param name="dto">The DTO.</param>
    /// <returns>The response.</returns>
    public static QuestionResponse From(QuestionDto dto) =>
        new(dto.Id, dto.Question, dto.AskedBy, dto.Church, dto.Status, dto.SubmittedAt, dto.Position);
}
