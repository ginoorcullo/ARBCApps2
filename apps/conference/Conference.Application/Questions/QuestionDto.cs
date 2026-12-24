using Conference.Domain.Questions;

namespace Conference.Application.Questions;

/// <summary>A question as clients see it. Never carries audit fields or user data (FR-029).</summary>
/// <param name="Id">The question id.</param>
/// <param name="Question">The text.</param>
/// <param name="AskedBy">The asker's name, or <see langword="null"/> for an anonymous question.</param>
/// <param name="Church">
/// The guest's church, or <see langword="null"/> (feature 013). Hosts and Admins only; never on the display (FR-010).
/// </param>
/// <param name="Status">The status name: <c>Waiting</c>, <c>InQueue</c>, <c>Done</c> or <c>Rejected</c>.</param>
/// <param name="SubmittedAt">When it was submitted, in UTC.</param>
/// <param name="Position">The queue position (1 is answered first) while In Queue; otherwise <see langword="null"/>.</param>
public sealed record QuestionDto(int Id, string Question, string? AskedBy, string? Church, string Status, DateTime SubmittedAt, int? Position)
{
    /// <summary>Builds the DTO from a loaded question (its queue entries included, for the position).</summary>
    /// <param name="question">The question.</param>
    /// <returns>The DTO.</returns>
    public static QuestionDto From(QuestionPool question) => new(
        question.Id,
        question.Question,
        question.AskedBy,
        question.OtherDetails.Church,
        question.QuestionStatusId.ToString(),
        question.CreatedDate,
        question.QueueEntries.SingleOrDefault(entry => entry.IsActive)?.Priority);
}
