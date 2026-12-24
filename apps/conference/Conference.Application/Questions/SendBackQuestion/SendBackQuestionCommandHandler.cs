using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Questions.SendBackQuestion;

/// <summary>Sends the question back through <see cref="QueueState"/>, so the questions behind it move up.</summary>
/// <param name="questions">Loads the question and the current queue.</param>
/// <param name="states">Loads the queue state.</param>
/// <param name="unitOfWork">Saves; a conflict comes back as a Result.</param>
/// <param name="notifier">Tells open screens the queue changed, after a successful save (feature 014).</param>
public sealed class SendBackQuestionCommandHandler(
    IQuestionRepository questions,
    IQueueStateRepository states,
    IUnitOfWork unitOfWork,
    IQuestionsChangedNotifier notifier) : IRequestHandler<SendBackQuestionCommand, Result<QuestionDto>>
{
    /// <inheritdoc />
    public async Task<Result<QuestionDto>> Handle(SendBackQuestionCommand request, CancellationToken cancellationToken)
    {
        QuestionPool? question = await questions.GetByIdAsync(request.QuestionId, cancellationToken);
        if (question is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        QueueState state = await states.GetAsync(cancellationToken);
        Result sentBack = state.SendBack(question, await questions.GetQueuedAsync(cancellationToken));
        if (sentBack.IsFailure)
        {
            return Result.Failure<QuestionDto>(sentBack.Error);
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
