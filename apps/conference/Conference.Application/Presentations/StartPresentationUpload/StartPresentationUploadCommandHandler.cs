using Conference.Application.Abstractions;
using Conference.Domain.Presentations;
using MediatR;
using Shared.Domain;

namespace Conference.Application.Presentations.StartPresentationUpload;

/// <summary>
/// Works out whose presentation it will be, then keeps the upload (feature 016, research R5). The Speaker's name is copied
/// into the presentation here, so showing and turning pages never need to look it up (FR-021).
/// </summary>
/// <param name="currentUser">Who is uploading.</param>
/// <param name="speakers">Looks up the Speaker that an Admin chose.</param>
/// <param name="store">Keeps the upload.</param>
/// <param name="options">The limits.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="notifier">Tells open screens about a clean-up the store did on the way.</param>
public sealed class StartPresentationUploadCommandHandler(
    ICurrentUser currentUser,
    ISpeakerDirectory speakers,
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
        Result<Owner> owner = caller switch
        {
            // An Admin must say which Speaker it's for; Admins have no presentation of their own (FR-008).
            { IsAdmin: true } => await FindSpeakerAsync(request.SpeakerId, cancellationToken),
            // A Speaker uploads for themselves only; naming anyone else is refused (FR-004).
            { IsSpeaker: true } when request.SpeakerId is null || request.SpeakerId == caller.UserId => Self(caller),
            _ => Result.Failure<Owner>(PresentationErrors.NotYours),
        };
        if (owner.IsFailure)
        {
            return Result.Failure<UploadStartedDto>(owner.Error);
        }

        Result<PresentationUpload> started = PresentationUpload.Start(
            owner.Value.Id,
            owner.Value.Name,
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

    /// <summary>
    /// The caller, by the name in their access token. Nothing is looked up, so a Speaker can upload during the event even
    /// when identity can't be reached.
    /// </summary>
    private Result<Owner> Self(PresentationCaller caller) =>
        Result.Success(new Owner(
            caller.UserId,
            currentUser.Name ?? throw new InvalidOperationException("The access token has no name. Identity always writes one.")));

    private async Task<Result<Owner>> FindSpeakerAsync(Guid? speakerId, CancellationToken cancellationToken)
    {
        if (speakerId is null)
        {
            return Result.Failure<Owner>(PresentationErrors.SpeakerNotFound);
        }

        Result<IReadOnlyList<SpeakerDto>> everyone = await speakers.ListSpeakersAsync(cancellationToken);
        if (everyone.IsFailure)
        {
            return Result.Failure<Owner>(everyone.Error);
        }

        SpeakerDto? speaker = everyone.Value.FirstOrDefault(candidate => candidate.Id == speakerId);
        return speaker is null
            ? Result.Failure<Owner>(PresentationErrors.SpeakerNotFound)
            : Result.Success(new Owner(speaker.Id, speaker.FullName));
    }

    /// <summary>The Speaker the presentation will belong to.</summary>
    private sealed record Owner(Guid Id, string Name);
}
