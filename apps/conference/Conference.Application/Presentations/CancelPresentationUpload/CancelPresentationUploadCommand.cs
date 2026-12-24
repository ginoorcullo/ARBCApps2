using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.CancelPresentationUpload;

/// <summary>The device stopped an upload: another file was chosen, or the page closed (feature 016).</summary>
/// <param name="UploadId">The upload.</param>
public sealed record CancelPresentationUploadCommand(Guid UploadId) : IRequest<Result>;

/// <summary>Drops the upload. Always succeeds; another user's upload is left alone (analysis F1).</summary>
/// <param name="currentUser">Who is cancelling.</param>
/// <param name="store">Drops the upload.</param>
/// <param name="notifier">Tells open screens about a clean-up the store did on the way.</param>
public sealed class CancelPresentationUploadCommandHandler(
    ICurrentUser currentUser,
    IPresentationStore store,
    IPresentationChangedNotifier notifier) : IRequestHandler<CancelPresentationUploadCommand, Result>
{
    /// <inheritdoc />
    public Task<Result> Handle(CancelPresentationUploadCommand request, CancellationToken cancellationToken) =>
        store.CancelUploadAsync(request.UploadId, currentUser.UserId, cancellationToken).FinishWithoutValueAsync(notifier, cancellationToken);
}
