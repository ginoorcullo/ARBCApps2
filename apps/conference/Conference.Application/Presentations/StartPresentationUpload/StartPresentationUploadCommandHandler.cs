using Conference.Application.Abstractions;
using Conference.Application.Abstractions.Persistence;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using MediatR;

namespace Conference.Application.Presentations.StartPresentationUpload;

/// <summary>
/// Works out whose presentation it will be, then keeps the upload (feature 016, research R5). The only database read in
/// the whole flow: the Speaker's name is copied into the presentation here, so showing and turning pages never need
/// the database (FR-021).
/// </summary>
/// <param name="currentUser">Who is uploading.</param>
/// <param name="users">Looks up the Speaker.</param>
/// <param name="store">Keeps the upload.</param>
/// <param name="options">The limits.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="notifier">Tells open screens about a clean-up the store did on the way.</param>
public sealed class StartPresentationUploadCommandHandler(
    ICurrentUser currentUser,
    IUserQueries users,
    IPresentationStore store,
    PresentationOptions options,
    TimeProvider timeProvider,
    IPresentationChangedNotifier notifier) : IRequestHandler<StartPresentationUploadCommand, Result<UploadStartedDto>>
{
    /// <inheritdoc />
    public async Task<Result<UploadStartedDto>> Handle(StartPresentationUploadCommand request, CancellationToken cancellationToken)
    {
        // The validator refuses these, so a missing value here is a programmer error, not user input.
        string fileName = request.FileName ?? throw new InvalidOperationException("StartPresentationUploadCommand reached its handler without FileName.");
        int pageCount = request.PageCount ?? throw new InvalidOperationException("StartPresentationUploadCommand reached its handler without PageCount.");

        PresentationCaller caller = currentUser.ToCaller();
        Guid? ownerId = caller switch
        {
            // A Speaker uploads for themselves only; naming anyone else is refused (FR-004).
            { IsSpeaker: true } when request.SpeakerId is null || request.SpeakerId == caller.UserId => caller.UserId,
            { IsSpeaker: true } => null,
            // An Admin must say which Speaker it's for; Admins have no presentation of their own (FR-008).
            { IsAdmin: true } => request.SpeakerId,
            _ => null,
        };

        if (ownerId is null)
        {
            return Result.Failure<UploadStartedDto>(caller.IsAdmin ? PresentationErrors.SpeakerNotFound : PresentationErrors.NotYours);
        }

        SpeakerDto? speaker = await users.GetSpeakerAsync(ownerId.Value, cancellationToken);
        if (speaker is null)
        {
            return Result.Failure<UploadStartedDto>(PresentationErrors.SpeakerNotFound);
        }

        Result<PresentationUpload> started = PresentationUpload.Start(
            speaker.Id,
            speaker.FullName,
            caller.UserId,
            caller.IsAdmin,
            fileName,
            pageCount,
            options.ToLimits(),
            timeProvider.GetUtcNow());
        if (started.IsFailure)
        {
            return Result.Failure<UploadStartedDto>(started.Error);
        }

        return await store.StartUploadAsync(started.Value, cancellationToken).FinishAsync(notifier, cancellationToken);
    }
}
