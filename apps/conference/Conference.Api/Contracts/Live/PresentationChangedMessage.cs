using Conference.Application.Presentations;

namespace Conference.Api.Contracts.Live;

/// <summary>
/// The <c>presentationChanged</c> message (feature 016, contracts/presentation-hub.md). Unlike <c>questionsChanged</c>,
/// it carries the screen state itself: every client allowed on the presentation hub may see exactly this, since it's
/// what the presentation screen shows (research R6). Same shape as <c>ScreenResponse</c>.
/// </summary>
/// <param name="InstanceId">New every time the API starts; revisions are compared only within one id.</param>
/// <param name="Revision">Goes up on every change of <paramref name="Current"/>.</param>
/// <param name="LibraryRevision">Goes up when a presentation is added, replaced, removed or swept.</param>
/// <param name="Current">What's on screen, or <see langword="null"/> for the black waiting view.</param>
public sealed record PresentationChangedMessage(Guid InstanceId, long Revision, long LibraryRevision, PresentationOnScreenMessage? Current)
{
    /// <summary>Builds the message from the screen state.</summary>
    /// <param name="snapshot">The screen state.</param>
    /// <returns>The message.</returns>
    public static PresentationChangedMessage From(ScreenSnapshot snapshot) => new(
        snapshot.InstanceId,
        snapshot.Revision,
        snapshot.LibraryRevision,
        snapshot.Current is OnScreenDto current
            ? new PresentationOnScreenMessage(current.PresentationId, current.OwnerId, current.OwnerName, current.PageNumber, current.PageCount)
            : null);
}

/// <summary>The presentation on screen, inside <see cref="PresentationChangedMessage"/>.</summary>
/// <param name="PresentationId">The presentation.</param>
/// <param name="OwnerId">Its Speaker.</param>
/// <param name="OwnerName">Its Speaker's name.</param>
/// <param name="PageNumber">The page on screen, from 1.</param>
/// <param name="PageCount">Its page count.</param>
public sealed record PresentationOnScreenMessage(Guid PresentationId, Guid OwnerId, string OwnerName, int PageNumber, int PageCount);
