using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.StopPresenting;

/// <summary>Stops the presentation on screen: the screens go black (feature 016).</summary>
public sealed record StopPresentingCommand : IRequest<Result<ScreenSnapshot>>;

/// <summary>Stops presenting (its Speaker or an Admin) and tells open screens, unless nothing was on screen.</summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="store">Holds the screen state.</param>
/// <param name="notifier">Tells open screens.</param>
public sealed class StopPresentingCommandHandler(
    ICurrentUser currentUser,
    IPresentationStore store,
    IPresentationChangedNotifier notifier) : IRequestHandler<StopPresentingCommand, Result<ScreenSnapshot>>
{
    /// <inheritdoc />
    public Task<Result<ScreenSnapshot>> Handle(StopPresentingCommand request, CancellationToken cancellationToken) =>
        store.StopAsync(currentUser.ToCaller(), cancellationToken).FinishAsync(notifier, cancellationToken);
}
