using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.SubmitQuestion;

/// <summary>Anyone, signed in or not, submits a question (FR-001 to FR-003).</summary>
/// <param name="Question">The text; trimmed, required, at most 2,000 characters.</param>
/// <param name="AskedBy">The asker's name; trimmed, at most 50 characters. Blank means anonymous.</param>
/// <param name="Church">
/// The guest's church (feature 013); trimmed, at most 60 characters. Blank means none. Optional, like
/// <c>QuestionPool.Create</c>'s, so callers that send no church stay as they are.
/// </param>
public sealed record SubmitQuestionCommand(string Question, string? AskedBy, string? Church = null) : IRequest<Result<QuestionDto>>;
