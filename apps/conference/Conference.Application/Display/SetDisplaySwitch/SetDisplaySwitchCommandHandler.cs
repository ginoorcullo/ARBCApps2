using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Application.Questions;
using Conference.Domain.Common;
using Conference.Domain.Questions;
using MediatR;

namespace Conference.Application.Display.SetDisplaySwitch;

/// <summary>
/// Sets the switch on the queue state row, which is stored, so it survives restarts (FR-022). The row's concurrency
/// token makes a flip and a simultaneous reorder conflict, which keeps the on-screen rule safe (research R3).
/// </summary>
/// <param name="states">Loads the queue state.</param>
/// <param name="unitOfWork">Saves; a conflict comes back as a Result.</param>
/// <param name="notifier">Tells open screens the switch's new position, after a successful save (feature 014).</param>
public sealed class SetDisplaySwitchCommandHandler(
    IQueueStateRepository states,
    IUnitOfWork unitOfWork,
    IQuestionsChangedNotifier notifier) : IRequestHandler<SetDisplaySwitchCommand, Result<DisplaySwitchDto>>
{
    /// <inheritdoc />
    public async Task<Result<DisplaySwitchDto>> Handle(SetDisplaySwitchCommand request, CancellationToken cancellationToken)
    {
        // The validator refuses null, so a missing value here is a programmer error, not user input.
        bool isLive = request.IsLive
            ?? throw new InvalidOperationException("SetDisplaySwitchCommand reached its handler without IsLive.");

        QueueState state = await states.GetAsync(cancellationToken);
        if (isLive)
        {
            state.GoLive();
        }
        else
        {
            state.GoOff();
        }

        Result saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (saved.IsFailure)
        {
            return Result.Failure<DisplaySwitchDto>(saved.Error);
        }

        await notifier.NotifyAsync(QuestionsChange.Display(state.IsDisplayLive), cancellationToken);
        return Result.Success(new DisplaySwitchDto(state.IsDisplayLive));
    }
}
