using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Questions.SaveQueueOrder;

/// <summary>
/// Applies the order through <see cref="QueueState.Reorder"/> and saves once. The queue state's concurrency token
/// refuses the save if another host changed the queue, or flipped the switch, in the meantime (research R3).
/// </summary>
/// <param name="questions">Loads the current queue.</param>
/// <param name="states">Loads the queue state.</param>
/// <param name="unitOfWork">Saves; a conflict comes back as a Result.</param>
/// <param name="queries">Reads the saved queue back for the response.</param>
/// <param name="options">The queue limit, reported with the queue.</param>
/// <param name="notifier">Tells open screens the queue changed, after a successful save (feature 014).</param>
public sealed class SaveQueueOrderCommandHandler(
    IQuestionRepository questions,
    IQueueStateRepository states,
    IUnitOfWork unitOfWork,
    IQuestionQueries queries,
    QueueOptions options,
    IQuestionsChangedNotifier notifier) : IRequestHandler<SaveQueueOrderCommand, Result<QueueDto>>
{
    /// <inheritdoc />
    public async Task<Result<QueueDto>> Handle(SaveQueueOrderCommand request, CancellationToken cancellationToken)
    {
        // The validator refuses null, so a missing value here is a programmer error, not user input.
        int version = request.Version
            ?? throw new InvalidOperationException("SaveQueueOrderCommand reached its handler without a version.");
        IReadOnlyList<int> order = request.QuestionIds
            ?? throw new InvalidOperationException("SaveQueueOrderCommand reached its handler without question ids.");

        QueueState state = await states.GetAsync(cancellationToken);
        IReadOnlyList<QuestionPool> queued = await questions.GetQueuedAsync(cancellationToken);

        Result reordered = state.Reorder(order, version, queued);
        if (reordered.IsFailure)
        {
            return Result.Failure<QueueDto>(reordered.Error);
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<QueueDto>(saved.Error);
        }

        await notifier.NotifyAsync(QuestionsChange.Queue, cancellationToken);
        return Result.Success(await queries.GetQueueAsync(options.MaxActiveEntries, cancellationToken));
    }
}
