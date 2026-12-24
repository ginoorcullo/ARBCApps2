using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Questions.QueueQuestion;

/// <summary>
/// Queues through <see cref="QueueState"/>, so the queue version rises and two hosts queueing at once can't both
/// save (research R3).
/// </summary>
/// <param name="questions">Loads the question and the current queue.</param>
/// <param name="states">Loads the queue state.</param>
/// <param name="unitOfWork">Saves; a conflict comes back as a Result.</param>
/// <param name="options">The queue limit.</param>
/// <param name="notifier">Tells open screens the queue changed, after a successful save (feature 014).</param>
public sealed class QueueQuestionCommandHandler(
    IQuestionRepository questions,
    IQueueStateRepository states,
    IUnitOfWork unitOfWork,
    QueueOptions options,
    IQuestionsChangedNotifier notifier) : IRequestHandler<QueueQuestionCommand, Result<QuestionDto>>
{
    /// <inheritdoc />
    public async Task<Result<QuestionDto>> Handle(QueueQuestionCommand request, CancellationToken cancellationToken)
    {
        QuestionPool? question = await questions.GetByIdAsync(request.QuestionId, cancellationToken);
        if (question is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        QueueState state = await states.GetAsync(cancellationToken);
        IReadOnlyList<QuestionPool> queued = await questions.GetQueuedAsync(cancellationToken);

        Result queuedResult = state.Enqueue(question, queued, options.MaxActiveEntries);
        if (queuedResult.IsFailure)
        {
            return Result.Failure<QuestionDto>(queuedResult.Error);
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
