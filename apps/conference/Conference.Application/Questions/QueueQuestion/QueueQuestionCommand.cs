using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.QueueQuestion;

/// <summary>A host puts a Waiting question at the end of the answering queue (FR-009, FR-010).</summary>
/// <param name="QuestionId">The question id.</param>
public sealed record QueueQuestionCommand(int QuestionId) : IRequest<Result<QuestionDto>>;
