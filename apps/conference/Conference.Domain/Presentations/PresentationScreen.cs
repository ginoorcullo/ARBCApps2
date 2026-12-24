using Conference.Domain.Common;

namespace Conference.Domain.Presentations;

/// <summary>What the presentation screens show right now (feature 016, data-model.md).</summary>
/// <param name="PresentationId">The presentation on screen.</param>
/// <param name="OwnerId">Its Speaker.</param>
/// <param name="OwnerName">Its Speaker's name.</param>
/// <param name="PageNumber">The page on screen, from 1.</param>
/// <param name="PageCount">The presentation's page count.</param>
public sealed record OnScreen(Guid PresentationId, Guid OwnerId, string OwnerName, int PageNumber, int PageCount);

/// <summary>
/// The one on-screen state for the whole app (feature 016, research R4). Every change raises <see cref="Revision"/>,
/// so screens can throw away anything older (Edge Cases: the last page turn wins).
/// </summary>
public sealed class PresentationScreen
{
    private bool _restored;

    /// <summary>
    /// New every time the API starts. The revisions live in memory and restart from 0 after a restart, so clients
    /// compare them only within one instance; a new id means "take this state as it is" (analysis I1).
    /// </summary>
    public Guid InstanceId { get; } = Guid.NewGuid();

    /// <summary>Goes up by 1 on every change of <see cref="Current"/>.</summary>
    public long Revision { get; private set; }

    /// <summary>Goes up by 1 whenever a presentation is completed, replaced, removed or swept.</summary>
    public long LibraryRevision { get; private set; }

    /// <summary>What's on screen, or <see langword="null"/> for the black waiting view (FR-018a).</summary>
    public OnScreen? Current { get; private set; }

    /// <summary>Starts presenting, turns a page or takes over the screens (FR-014: the newest Start wins).</summary>
    /// <param name="presentation">The presentation to show.</param>
    /// <param name="pageNumber">The page to show.</param>
    /// <param name="caller">Who is asking.</param>
    /// <returns>
    /// Whether anything changed (showing exactly the current state again changes nothing), or
    /// <see cref="PresentationErrors.NotYours"/> / <see cref="PresentationErrors.PageOutOfRange"/>.
    /// </returns>
    public Result<bool> Show(Presentation presentation, int pageNumber, PresentationCaller caller)
    {
        if (!PresentationRules.CanControl(presentation, caller))
        {
            return Result.Failure<bool>(PresentationErrors.NotYours);
        }

        if (pageNumber < 1 || pageNumber > presentation.Pages.Count)
        {
            return Result.Failure<bool>(PresentationErrors.PageOutOfRange);
        }

        OnScreen next = new(presentation.Id, presentation.OwnerId, presentation.OwnerName, pageNumber, presentation.Pages.Count);
        if (next == Current)
        {
            return Result.Success(false);
        }

        Current = next;
        Revision++;
        return Result.Success(true);
    }

    /// <summary>Stops the presentation on screen: the screens go black.</summary>
    /// <param name="caller">Who is asking.</param>
    /// <returns>
    /// Whether anything changed (nothing on screen changes nothing), or <see cref="PresentationErrors.NotYours"/> unless
    /// the caller is an Admin or owns what's on screen.
    /// </returns>
    public Result<bool> Stop(PresentationCaller caller)
    {
        if (Current is null)
        {
            return Result.Success(false);
        }

        if (!caller.IsAdmin && !(caller.IsSpeaker && Current.OwnerId == caller.UserId))
        {
            return Result.Failure<bool>(PresentationErrors.NotYours);
        }

        Current = null;
        Revision++;
        return Result.Success(true);
    }

    /// <summary>
    /// Clears the screens if they show <paramref name="presentationId"/>, because it was removed, replaced or swept
    /// (FR-009). Not a caller action.
    /// </summary>
    /// <param name="presentationId">The presentation that went away.</param>
    /// <returns>Whether the screens changed.</returns>
    public bool Forget(Guid presentationId)
    {
        if (Current?.PresentationId != presentationId)
        {
            return false;
        }

        Current = null;
        Revision++;
        return true;
    }

    /// <summary>Records that a presentation was completed, replaced, removed or swept.</summary>
    public void LibraryChanged() => LibraryRevision++;

    /// <summary>
    /// Takes a state another copy of the API saved after this one started, during a deploy's overlap (feature 018,
    /// research R6 "Catching up after a deploy"). Not a caller action: the other copy already checked who asked. The
    /// caller checks that the presentation exists here and the page is in range.
    /// </summary>
    /// <param name="current">What the other copy put on screen, or <see langword="null"/> for nothing.</param>
    /// <returns>Whether the screens changed.</returns>
    public bool Adopt(OnScreen? current)
    {
        if (current == Current)
        {
            return false;
        }

        Current = current;
        Revision++;
        return true;
    }

    /// <summary>
    /// Puts back what was on screen before a restart (feature 018, data-model.md "PresentationScreen"). The caller
    /// checks that the presentation was restored and the page is in range.
    /// </summary>
    /// <param name="current">What was on screen, or <see langword="null"/> for nothing.</param>
    /// <exception cref="InvalidOperationException">The screen was restored or changed already.</exception>
    public void Restore(OnScreen? current)
    {
        // A restore after a change would overwrite a newer state with an older one; that's a programming error.
        if (_restored || Revision != 0 || Current is not null)
        {
            throw new InvalidOperationException("The screen can be restored only once, before any change.");
        }

        _restored = true;
        Current = current;
        Revision = current is null ? 0 : 1;
    }
}
