using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.ShowPresentationPage;

/// <summary>
/// Changes what the screens show and tells them, unless nothing changed. Never touches the database, so a talk keeps
/// running while it's asleep (FR-021).
/// </summary>
/// <param name="currentUser">Who is asking.</param>
/// <param name="store">Holds the screen state.</param>
/// <param name="notifier">Tells open screens.</param>
public sealed class ShowPresentationPageCommandHandler(
    ICurrentUser currentUser,
    IPresentationStore store,
    IPresentationChangedNotifier notifier) : IRequestHandler<ShowPresentationPageCommand, Result<ScreenSnapshot>>
{
    /// <inheritdoc />
    public Task<Result<ScreenSnapshot>> Handle(ShowPresentationPageCommand request, CancellationToken cancellationToken)
    {
        // The validator refuses these, so a missing value here is a programmer error, not user input.
        Guid presentationId = request.PresentationId ?? throw new InvalidOperationException("ShowPresentationPageCommand reached its handler without PresentationId.");
        int pageNumber = request.PageNumber ?? throw new InvalidOperationException("ShowPresentationPageCommand reached its handler without PageNumber.");

        return store.ShowAsync(presentationId, pageNumber, currentUser.ToCaller(), cancellationToken).FinishAsync(notifier, cancellationToken);
    }
}
