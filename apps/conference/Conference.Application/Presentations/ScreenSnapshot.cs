using Conference.Domain.Presentations;

namespace Conference.Application.Presentations;

/// <summary>What the presentation screens show (feature 016). Also the content of every hub message (research R6).</summary>
/// <param name="InstanceId">New every time the API starts; revisions are compared only within one id (analysis I1).</param>
/// <param name="Revision">Goes up on every change of <paramref name="Current"/>.</param>
/// <param name="LibraryRevision">Goes up when a presentation is added, replaced, removed or swept.</param>
/// <param name="Current">What's on screen, or <see langword="null"/> for the black waiting view.</param>
public sealed record ScreenSnapshot(Guid InstanceId, long Revision, long LibraryRevision, OnScreenDto? Current)
{
    /// <summary>Reads the screen state.</summary>
    /// <param name="screen">The screen.</param>
    /// <returns>A copy that can't change.</returns>
    public static ScreenSnapshot From(PresentationScreen screen) => new(
        screen.InstanceId,
        screen.Revision,
        screen.LibraryRevision,
        screen.Current is OnScreen current ? OnScreenDto.From(current) : null);
}

/// <summary>The presentation on screen.</summary>
/// <param name="PresentationId">The presentation.</param>
/// <param name="OwnerId">Its Speaker.</param>
/// <param name="OwnerName">Its Speaker's name.</param>
/// <param name="PageNumber">The page on screen, from 1.</param>
/// <param name="PageCount">Its page count.</param>
public sealed record OnScreenDto(Guid PresentationId, Guid OwnerId, string OwnerName, int PageNumber, int PageCount)
{
    /// <summary>Reads the on-screen state.</summary>
    /// <param name="current">What's on screen.</param>
    /// <returns>The DTO.</returns>
    public static OnScreenDto From(OnScreen current) =>
        new(current.PresentationId, current.OwnerId, current.OwnerName, current.PageNumber, current.PageCount);
}
