using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Questions.SubmitQuestion;

/// <summary>Stores the question as Waiting. The domain trims and checks it again, as a backstop to the validator.</summary>
/// <param name="questions">Adds the question.</param>
/// <param name="unitOfWork">Saves it.</param>
/// <param name="notifier">Tells open host screens a new question is waiting, after a successful save (feature 014).</param>
public sealed class SubmitQuestionCommandHandler(
    IQuestionRepository questions,
    IUnitOfWork unitOfWork,
    IQuestionsChangedNotifier notifier) : IRequestHandler<SubmitQuestionCommand, Result<QuestionDto>>
{
    /// <inheritdoc />
    public async Task<Result<QuestionDto>> Handle(SubmitQuestionCommand request, CancellationToken cancellationToken)
    {
        Result<QuestionPool> created = QuestionPool.Create(request.Question, request.AskedBy, request.Church);
        if (created.IsFailure)
        {
            return Result.Failure<QuestionDto>(created.Error);
        }

        QuestionPool question = created.Value;
        questions.Add(question);
        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<QuestionDto>(saved.Error);
        }

        await notifier.NotifyAsync(QuestionsChange.Pool, cancellationToken);
        return Result.Success(QuestionDto.From(question));
    }
}
