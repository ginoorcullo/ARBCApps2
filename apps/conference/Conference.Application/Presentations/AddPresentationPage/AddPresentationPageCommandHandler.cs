using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.AddPresentationPage;

/// <summary>
/// Adds a page to an upload. Only the user who started the upload may; any refusal drops the whole upload (FR-010a).
/// </summary>
/// <param name="currentUser">Who is sending.</param>
/// <param name="store">Keeps the page.</param>
/// <param name="notifier">Tells open screens about a clean-up the store did on the way.</param>
public sealed class AddPresentationPageCommandHandler(
    ICurrentUser currentUser,
    IPresentationStore store,
    IPresentationChangedNotifier notifier) : IRequestHandler<AddPresentationPageCommand, Result>
{
    /// <inheritdoc />
    public Task<Result> Handle(AddPresentationPageCommand request, CancellationToken cancellationToken)
    {
        // The validator refuses a missing number, so this is a programmer error, not user input.
        int pageNumber = request.PageNumber ?? throw new InvalidOperationException("AddPresentationPageCommand reached its handler without PageNumber.");

        return store
            .AddPageAsync(request.UploadId, pageNumber, request.ContentType, request.Content, currentUser.UserId, cancellationToken)
            .FinishWithoutValueAsync(notifier, cancellationToken);
    }
}
