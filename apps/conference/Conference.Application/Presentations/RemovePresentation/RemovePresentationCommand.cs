using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.RemovePresentation;

/// <summary>A Speaker removes their presentation, or an Admin removes anyone's (feature 016, FR-008b, FR-009).</summary>
/// <param name="PresentationId">The presentation.</param>
public sealed record RemovePresentationCommand(Guid PresentationId) : IRequest<Result>;

/// <summary>Removes the presentation; if it was on screen, the screens go black.</summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="store">Removes it.</param>
/// <param name="notifier">Tells open screens.</param>
public sealed class RemovePresentationCommandHandler(
    ICurrentUser currentUser,
    IPresentationStore store,
    IPresentationChangedNotifier notifier) : IRequestHandler<RemovePresentationCommand, Result>
{
    /// <inheritdoc />
    public Task<Result> Handle(RemovePresentationCommand request, CancellationToken cancellationToken) =>
        store.RemoveAsync(request.PresentationId, currentUser.ToCaller(), cancellationToken).FinishWithoutValueAsync(notifier, cancellationToken);
}
