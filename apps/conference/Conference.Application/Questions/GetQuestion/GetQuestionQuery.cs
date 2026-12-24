using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Questions.GetQuestion;

/// <summary>A host reads one question, in any status (FR-008).</summary>
/// <param name="Id">The question id.</param>
public sealed record GetQuestionQuery(int Id) : IRequest<Result<QuestionDto>>;
