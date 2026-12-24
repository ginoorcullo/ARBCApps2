using Conference.Application.Presentations;
using Conference.Domain.Common;
using Conference.Domain.Presentations;

namespace Conference.Application.Abstractions;

/// <summary>
/// The result of a store call (feature 016): the outcome, the screen state afterwards, and whether open screens must be
/// told (the screen or the library changed, including through the clean-up sweep).
/// </summary>
/// <typeparam name="T">The value of a successful call.</typeparam>
/// <param name="Result">Success with a value, or the refusal.</param>
/// <param name="Snapshot">The screen state after the call.</param>
/// <param name="Notify">Whether handlers must call <see cref="IPresentationChangedNotifier"/>.</param>
public sealed record StoreOutcome<T>(Result<T> Result, ScreenSnapshot Snapshot, bool Notify);

/// <summary>
/// Where presentations, pending uploads and the screen state live. Since feature 018 the presentations' pages and
/// details, and what's on screen, are kept in storage outside the process (Cloudflare R2), so they survive restarts;
/// the API keeps an index of the details in memory, and pending uploads in memory only. Never the database.
/// </summary>
/// <remarks>
/// Every call first removes presentations idle past their limit (never the one on screen) and uploads idle past theirs,
/// and reports it through <see cref="StoreOutcome{T}.Notify"/>. Every call except
/// <see cref="CancelUploadAsync"/> can answer <see cref="PresentationErrors.StorageUnavailable"/> while the
/// presentations aren't loaded yet after a start (at most 10 s of waiting); the methods that read or write storage can
/// also answer it when storage fails. A refusal with that error changed nothing that matters to the caller.
/// </remarks>
public interface IPresentationStore
{
    /// <summary>Keeps a new upload, unless all presentations and uploads already fill the server.</summary>
    /// <param name="upload">The upload, started by the Domain.</param>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>
    /// Its id, <see cref="PresentationErrors.ServerFull"/> (the owner's own presentation isn't counted), or
    /// <see cref="PresentationErrors.StorageUnavailable"/>.
    /// </returns>
    Task<StoreOutcome<UploadStartedDto>> StartUploadAsync(PresentationUpload upload, CancellationToken cancellationToken);

    /// <summary>Adds a page and writes it to storage. Any refusal drops the whole upload (FR-010a).</summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="pageNumber">The page number.</param>
    /// <param name="contentType">The declared content type.</param>
    /// <param name="content">The picture's bytes.</param>
    /// <param name="callerId">Who is sending; only the user who started the upload may.</param>
    /// <param name="cancellationToken">Cancels the wait and the write.</param>
    /// <returns>
    /// Success, <see cref="PresentationErrors.UploadNotFound"/>, <see cref="PresentationErrors.ServerFull"/>, a page
    /// refusal from <see cref="PresentationUpload.AddPage"/>, or <see cref="PresentationErrors.StorageUnavailable"/>
    /// when the page couldn't be written.
    /// </returns>
    Task<StoreOutcome<bool>> AddPageAsync(
        Guid uploadId,
        int pageNumber,
        string? contentType,
        byte[] content,
        Guid callerId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Turns a complete upload into the owner's presentation, replacing their earlier one (FR-008). If that one was on
    /// screen, the screens go black (FR-009). A failure drops the upload; a storage failure leaves the earlier
    /// presentation in place.
    /// </summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="callerId">Who is completing; only the user who started the upload may.</param>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>
    /// The presentation, <see cref="PresentationErrors.UploadNotFound"/>, <see cref="PresentationErrors.UploadIncomplete"/>
    /// or <see cref="PresentationErrors.StorageUnavailable"/>.
    /// </returns>
    Task<StoreOutcome<PresentationDto>> CompleteUploadAsync(Guid uploadId, Guid callerId, CancellationToken cancellationToken);

    /// <summary>Drops an upload. Does nothing for an unknown upload or another user's (analysis F1).</summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="callerId">Who is cancelling.</param>
    /// <param name="cancellationToken">Not used to stop the clean-up, which is best effort.</param>
    /// <returns>Always success.</returns>
    Task<StoreOutcome<bool>> CancelUploadAsync(Guid uploadId, Guid callerId, CancellationToken cancellationToken);

    /// <summary>Removes a presentation (its owner or an Admin). If it was on screen, the screens go black.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="caller">Who is asking.</param>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>
    /// Success, <see cref="PresentationErrors.NotFound"/>, <see cref="PresentationErrors.NotYours"/>, or
    /// <see cref="PresentationErrors.StorageUnavailable"/> when it couldn't be removed from storage (nothing removed).
    /// </returns>
    Task<StoreOutcome<bool>> RemoveAsync(Guid presentationId, PresentationCaller caller, CancellationToken cancellationToken);

    /// <summary>The presentations the caller may see: all for an Admin, their own (0 or 1) for a Speaker.</summary>
    /// <param name="caller">Who is asking.</param>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>The presentations, newest first, or <see cref="PresentationErrors.StorageUnavailable"/>.</returns>
    Task<StoreOutcome<IReadOnlyList<PresentationDto>>> ListAsync(PresentationCaller caller, CancellationToken cancellationToken);

    /// <summary>One page picture, read from storage.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="pageNumber">The page number.</param>
    /// <param name="caller">Who is asking (<see cref="PresentationRules.CanReadPages"/>).</param>
    /// <param name="cancellationToken">Cancels the wait and the read.</param>
    /// <returns>
    /// The page, <see cref="PresentationErrors.NotFound"/>, <see cref="PresentationErrors.NotYours"/>,
    /// <see cref="PresentationErrors.PageOutOfRange"/>, or <see cref="PresentationErrors.StorageUnavailable"/> when it
    /// couldn't be read.
    /// </returns>
    Task<StoreOutcome<PresentationPageDto>> GetPageAsync(
        Guid presentationId,
        int pageNumber,
        PresentationCaller caller,
        CancellationToken cancellationToken);

    /// <summary>Starts presenting, turns a page or takes over the screens. Never waits for storage to save it.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="pageNumber">The page.</param>
    /// <param name="caller">Who is asking.</param>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>
    /// The screen state, or <see cref="PresentationErrors.NotFound"/>, <see cref="PresentationErrors.NotYours"/>,
    /// <see cref="PresentationErrors.PageOutOfRange"/>, <see cref="PresentationErrors.StorageUnavailable"/>.
    /// </returns>
    Task<StoreOutcome<ScreenSnapshot>> ShowAsync(
        Guid presentationId,
        int pageNumber,
        PresentationCaller caller,
        CancellationToken cancellationToken);

    /// <summary>Stops the presentation on screen.</summary>
    /// <param name="caller">Who is asking.</param>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>
    /// The screen state, or <see cref="PresentationErrors.NotYours"/>, <see cref="PresentationErrors.StorageUnavailable"/>.
    /// </returns>
    Task<StoreOutcome<ScreenSnapshot>> StopAsync(PresentationCaller caller, CancellationToken cancellationToken);

    /// <summary>The screen state.</summary>
    /// <param name="cancellationToken">Cancels the wait for the presentations to load.</param>
    /// <returns>The screen state, or <see cref="PresentationErrors.StorageUnavailable"/>.</returns>
    Task<StoreOutcome<ScreenSnapshot>> GetScreenAsync(CancellationToken cancellationToken);
}
