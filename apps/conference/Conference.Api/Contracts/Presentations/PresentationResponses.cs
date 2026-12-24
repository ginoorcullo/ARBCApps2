using Conference.Application.Presentations;

namespace Conference.Api.Contracts.Presentations;

/// <summary>A started upload (feature 016).</summary>
/// <param name="UploadId">The id the pages and the completion refer to.</param>
public sealed record UploadStartedResponse(Guid UploadId)
{
    /// <summary>Builds the response.</summary>
    /// <param name="dto">The started upload.</param>
    /// <returns>The response.</returns>
    public static UploadStartedResponse From(UploadStartedDto dto) => new(dto.UploadId);
}

/// <summary>A stored presentation, without its pages (feature 016, FR-008b).</summary>
/// <param name="Id">The presentation's id (new per upload).</param>
/// <param name="OwnerId">The Speaker it belongs to.</param>
/// <param name="OwnerName">The Speaker's first and last name.</param>
/// <param name="FileName">The original file's name.</param>
/// <param name="PageCount">How many pages it has.</param>
/// <param name="TotalBytes">The pages' total size.</param>
/// <param name="UploadedAt">When the upload completed.</param>
/// <param name="UploadedByAdmin">Whether an Admin uploaded it for the Speaker.</param>
public sealed record PresentationResponse(
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    string FileName,
    int PageCount,
    long TotalBytes,
    DateTimeOffset UploadedAt,
    bool UploadedByAdmin)
{
    /// <summary>Builds the response.</summary>
    /// <param name="dto">The presentation.</param>
    /// <returns>The response.</returns>
    public static PresentationResponse From(PresentationDto dto) =>
        new(dto.Id, dto.OwnerId, dto.OwnerName, dto.FileName, dto.PageCount, dto.TotalBytes, dto.UploadedAt, dto.UploadedByAdmin);
}

/// <summary>A Speaker account an Admin can upload for (feature 016, FR-008c).</summary>
/// <param name="Id">The account's id.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
public sealed record SpeakerResponse(Guid Id, string FirstName, string LastName)
{
    /// <summary>Builds the response.</summary>
    /// <param name="dto">The Speaker.</param>
    /// <returns>The response.</returns>
    public static SpeakerResponse From(SpeakerDto dto) => new(dto.Id, dto.FirstName, dto.LastName);
}

/// <summary>
/// What the presentation screens show (feature 016). The same shape as the hub's <c>presentationChanged</c> message.
/// </summary>
/// <param name="InstanceId">New every time the API starts; compare revisions only within one id.</param>
/// <param name="Revision">Goes up on every change of <paramref name="Current"/>.</param>
/// <param name="LibraryRevision">Goes up when a presentation is added, replaced, removed or swept.</param>
/// <param name="Current">What's on screen, or <see langword="null"/> for the black waiting view.</param>
public sealed record ScreenResponse(Guid InstanceId, long Revision, long LibraryRevision, OnScreenResponse? Current)
{
    /// <summary>Builds the response.</summary>
    /// <param name="snapshot">The screen state.</param>
    /// <returns>The response.</returns>
    public static ScreenResponse From(ScreenSnapshot snapshot) => new(
        snapshot.InstanceId,
        snapshot.Revision,
        snapshot.LibraryRevision,
        snapshot.Current is OnScreenDto current
            ? new OnScreenResponse(current.PresentationId, current.OwnerId, current.OwnerName, current.PageNumber, current.PageCount)
            : null);
}

/// <summary>The presentation on screen.</summary>
/// <param name="PresentationId">The presentation.</param>
/// <param name="OwnerId">Its Speaker.</param>
/// <param name="OwnerName">Its Speaker's name.</param>
/// <param name="PageNumber">The page on screen, from 1.</param>
/// <param name="PageCount">Its page count.</param>
public sealed record OnScreenResponse(Guid PresentationId, Guid OwnerId, string OwnerName, int PageNumber, int PageCount);
