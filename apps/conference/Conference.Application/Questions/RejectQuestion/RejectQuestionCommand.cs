using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.RejectQuestion;

/// <summary>
/// A host rejects a Waiting or queued question (FR-013). A Co-Host may reject only a Waiting question; a queued one
/// needs a Host or Admin (feature 015).
/// </summary>
/// <param name="QuestionId">The question id.</param>
public sealed record RejectQuestionCommand(int QuestionId) : IRequest<Result<QuestionDto>>;
