using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.MarkQuestionDone;

/// <summary>A host marks a queued question answered (FR-011).</summary>
/// <param name="QuestionId">The question id.</param>
public sealed record MarkQuestionDoneCommand(int QuestionId) : IRequest<Result<QuestionDto>>;
