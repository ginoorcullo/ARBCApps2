using Conference.Domain.Common;

namespace Conference.Domain.Presentations;

/// <summary>
/// Expected failures when uploading and presenting (feature 016, contracts/presentations-api.md "Error codes"). The web
/// app maps each code to the same text.
/// </summary>
public static class PresentationErrors
{
    /// <summary>No such presentation, or it was removed, replaced or swept.</summary>
    public static readonly Error NotFound = new("Presentation.NotFound", "This presentation is no longer on the server.", ErrorType.NotFound);

    /// <summary>A Speaker acting on another Speaker's presentation or upload.</summary>
    public static readonly Error NotYours = new("Presentation.NotYours", "That's another Speaker's presentation.", ErrorType.Forbidden);

    /// <summary>An Admin's upload names no Speaker, or an account that isn't a Speaker (FR-008c).</summary>
    public static readonly Error SpeakerNotFound = new("Presentation.SpeakerNotFound", "Choose a Speaker account.", ErrorType.NotFound);

    /// <summary>More pages than allowed, or none (FR-007b).</summary>
    public static readonly Error TooManyPages = new("Presentation.TooManyPages", "A presentation can have at most 200 pages.");

    /// <summary>A page number outside 1 to the page count.</summary>
    public static readonly Error PageOutOfRange = new("Presentation.PageOutOfRange", "That page doesn't exist.");

    /// <summary>A page that isn't a JPEG, PNG or WebP picture, or whose bytes don't match its content type (FR-010a).</summary>
    public static readonly Error PageNotPicture = new("Presentation.PageNotPicture", "This page couldn't be uploaded. Prepare the file again.");

    /// <summary>One page above the per-page limit.</summary>
    public static readonly Error PageTooLarge = new("Presentation.PageTooLarge", "A page is too large. Prepare the file again.");

    /// <summary>The pages add up to more than one presentation may hold (FR-007b).</summary>
    public static readonly Error TooLarge = new("Presentation.TooLarge", "The prepared pages are larger than 40 MB. Remove some pages and try again.");

    /// <summary>All presentations together would pass the server's limit (FR-008a).</summary>
    public static readonly Error ServerFull = new(
        "Presentation.ServerFull",
        "The server has no room for this presentation right now. Ask an Admin to remove one that is no longer needed.",
        ErrorType.Conflict);

    /// <summary>The upload is unknown, expired, cancelled, dropped after a refusal, or another user's.</summary>
    public static readonly Error UploadNotFound = new("Presentation.UploadNotFound", "The upload stopped. Choose the file again.", ErrorType.NotFound);

    /// <summary>Complete was asked for while pages were missing.</summary>
    public static readonly Error UploadIncomplete = new("Presentation.UploadIncomplete", "Some pages didn't arrive. Choose the file again.");

    /// <summary>
    /// The storage that keeps presentations can't be reached or refused, or the presentations aren't loaded yet after a
    /// start (feature 018). Nothing was changed; the caller may try again.
    /// </summary>
    public static readonly Error StorageUnavailable = new(
        "Presentation.StorageUnavailable",
        "Presentations can't be reached right now.",
        ErrorType.Unavailable);

    /// <summary>
    /// A stored presentation failed <see cref="Presentation.Restore"/> (feature 018). Internal only: the loader logs and
    /// repairs it, and it never reaches a client.
    /// </summary>
    public static readonly Error Corrupt = new("Presentation.Corrupt", "A stored presentation couldn't be read.", ErrorType.Validation);
}
