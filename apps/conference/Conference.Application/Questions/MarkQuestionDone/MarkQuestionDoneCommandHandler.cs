using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Questions.MarkQuestionDone;

/// <summary>Marks the question Done through <see cref="QueueState"/>, so the questions behind it move up.</summary>
/// <param name="questions">Loads the question and the current queue.</param>
/// <param name="states">Loads the queue state.</param>
/// <param name="unitOfWork">Saves; a conflict comes back as a Result.</param>
/// <param name="notifier">Tells open screens the queue changed, after a successful save (feature 014).</param>
public sealed class MarkQuestionDoneCommandHandler(
    IQuestionRepository questions,
    IQueueStateRepository states,
    IUnitOfWork unitOfWork,
    IQuestionsChangedNotifier notifier) : IRequestHandler<MarkQuestionDoneCommand, Result<QuestionDto>>
{
    /// <inheritdoc />
    public async Task<Result<QuestionDto>> Handle(MarkQuestionDoneCommand request, CancellationToken cancellationToken)
    {
        QuestionPool? question = await questions.GetByIdAsync(request.QuestionId, cancellationToken);
        if (question is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        QueueState state = await states.GetAsync(cancellationToken);
        Result done = state.MarkDone(question, await questions.GetQueuedAsync(cancellationToken));
        if (done.IsFailure)
        {
            return Result.Failure<QuestionDto>(done.Error);
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<QuestionDto>(saved.Error);
        }

        await notifier.NotifyAsync(QuestionsChange.Queue, cancellationToken);
        return Result.Success(QuestionDto.From(question));
    }
}
