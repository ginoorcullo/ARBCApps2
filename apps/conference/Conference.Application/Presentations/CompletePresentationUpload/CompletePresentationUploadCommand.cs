using Conference.Application.Abstractions;
using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Presentations.CompletePresentationUpload;

/// <summary>
/// Every page is in: the upload becomes the Speaker's presentation, replacing their earlier one (feature 016, FR-008).
/// </summary>
/// <param name="UploadId">The upload.</param>
public sealed record CompletePresentationUploadCommand(Guid UploadId) : IRequest<Result<PresentationDto>>;

/// <summary>Completes the upload and tells open screens: the library changed, and maybe the screen (FR-009).</summary>
/// <param name="currentUser">Who is completing; only the user who started the upload may.</param>
/// <param name="store">Keeps the presentation.</param>
/// <param name="notifier">Tells open screens.</param>
public sealed class CompletePresentationUploadCommandHandler(
    ICurrentUser currentUser,
    IPresentationStore store,
    IPresentationChangedNotifier notifier) : IRequestHandler<CompletePresentationUploadCommand, Result<PresentationDto>>
{
    /// <inheritdoc />
    public Task<Result<PresentationDto>> Handle(CompletePresentationUploadCommand request, CancellationToken cancellationToken) =>
        store.CompleteUploadAsync(request.UploadId, currentUser.UserId, cancellationToken).FinishAsync(notifier, cancellationToken);
}
