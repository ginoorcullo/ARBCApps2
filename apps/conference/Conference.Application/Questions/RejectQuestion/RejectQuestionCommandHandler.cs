using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using Conference.Domain.References;
using MediatR;

namespace Conference.Application.Questions.RejectQuestion;

/// <summary>
/// A queued question is rejected through <see cref="QueueState"/>, so the questions behind it move up and the queue
/// version rises. Any other question doesn't touch the queue, so the queue isn't loaded (rejecting spam from the pool
/// is the common case).
/// </summary>
/// <param name="questions">Loads the question and, for a queued one, the current queue.</param>
/// <param name="states">Loads the queue state, for a queued question.</param>
/// <param name="unitOfWork">Saves; a conflict comes back as a Result.</param>
/// <param name="notifier">
/// Tells open screens what changed, after a successful save (feature 014): the queue for a queued question, else only
/// the pool, so a display window doesn't read again when spam is rejected from the pool.
/// </param>
/// <param name="currentUser">
/// Who is rejecting. Rejecting a queued question changes the queue, which only a queue manager may do; the endpoint's
/// policy can't see the question's status, so the check is here (feature 015, research R4).
/// </param>
public sealed class RejectQuestionCommandHandler(
    IQuestionRepository questions,
    IQueueStateRepository states,
    IUnitOfWork unitOfWork,
    IQuestionsChangedNotifier notifier,
    ICurrentUser currentUser) : IRequestHandler<RejectQuestionCommand, Result<QuestionDto>>
{
    /// <inheritdoc />
    public async Task<Result<QuestionDto>> Handle(RejectQuestionCommand request, CancellationToken cancellationToken)
    {
        QuestionPool? question = await questions.GetByIdAsync(request.QuestionId, cancellationToken);
        if (question is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        Result rejected;
        bool wasQueued = question.QuestionStatusId == QuestionStatusId.InQueue;
        if (wasQueued)
        {
            if (!AccessPermissions.CanManageQueue(currentUser.AccessLevel))
            {
                return Result.Failure<QuestionDto>(QuestionErrors.QueueChangeNotAllowed);
            }

            QueueState state = await states.GetAsync(cancellationToken);
            IReadOnlyList<QuestionPool> queued = await questions.GetQueuedAsync(cancellationToken);
            rejected = state.Reject(question, queued);
        }
        else
        {
            rejected = question.Reject();
        }

        if (rejected.IsFailure)
        {
            return Result.Failure<QuestionDto>(rejected.Error);
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<QuestionDto>(saved.Error);
        }

        await notifier.NotifyAsync(wasQueued ? QuestionsChange.Queue : QuestionsChange.Pool, cancellationToken);
        return Result.Success(QuestionDto.From(question));
    }
}
