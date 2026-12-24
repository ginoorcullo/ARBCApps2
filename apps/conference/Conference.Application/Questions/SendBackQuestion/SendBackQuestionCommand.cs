using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.SendBackQuestion;

/// <summary>A host sends a queued question back to Waiting, to answer it later (FR-012).</summary>
/// <param name="QuestionId">The question id.</param>
public sealed record SendBackQuestionCommand(int QuestionId) : IRequest<Result<QuestionDto>>;
