using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.References;
using MediatR;

namespace Conference.Application.Questions.ListQuestions;

/// <summary>Reads the list through the query projection. The validator has already checked the status.</summary>
/// <param name="queries">Question projections.</param>
public sealed class ListQuestionsQueryHandler(IQuestionQueries queries)
    : IRequestHandler<ListQuestionsQuery, Result<IReadOnlyList<QuestionDto>>>
{
    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<QuestionDto>>> Handle(ListQuestionsQuery request, CancellationToken cancellationToken)
    {
        QuestionStatusId? status = ListQuestionsQuery.ParseStatus(request.Status);
        if (request.Status is not null && status is null)
        {
            // The validator refuses unknown names, so this is a programmer error, not user input.
            throw new InvalidOperationException("ListQuestionsQuery reached its handler with a status the validator refuses.");
        }

        return Result.Success(await queries.ListAsync(status, cancellationToken));
    }
}
