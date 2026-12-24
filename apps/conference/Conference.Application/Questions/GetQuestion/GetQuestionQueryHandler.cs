using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Questions.GetQuestion;

/// <summary>Reads the question through the query projection.</summary>
/// <param name="queries">Question projections.</param>
public sealed class GetQuestionQueryHandler(IQuestionQueries queries) : IRequestHandler<GetQuestionQuery, Result<QuestionDto>>
{
    /// <inheritdoc />
    public async Task<Result<QuestionDto>> Handle(GetQuestionQuery request, CancellationToken cancellationToken)
    {
        QuestionDto? question = await queries.GetByIdAsync(request.Id, cancellationToken);

        return question is null ? Result.Failure<QuestionDto>(QuestionErrors.NotFound) : Result.Success(question);
    }
}
