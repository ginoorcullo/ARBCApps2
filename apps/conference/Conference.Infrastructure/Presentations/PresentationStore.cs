using System.Diagnostics.CodeAnalysis;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Microsoft.Extensions.Logging;

namespace Conference.Infrastructure.Presentations;

/// <summary>
/// Presentations, uploads in progress and the screen state (features 016 and 018). The details live in an in-memory
/// index; the pages and the details also live in the bucket, so presentations survive a restart (research R3, R7).
/// </summary>
/// <remarks>
/// <para>
/// <b>Lock discipline.</b> One lock guards the index, as in feature 016. Storage is never called inside it: each call
/// decides under the lock, talks to storage outside it, and commits under the lock again. Uploads in progress are
/// kept in memory only, by design (a restart loses them).
/// </para>
/// <para>
/// <b>The manifest is the commit</b> (contracts/storage-layout.md "Rules"). Completion copies the pages into place,
/// then writes the manifest, then swaps the presentation in. Removal deletes the manifest before answering. Anything
/// left behind by a failure (pages without a manifest, uploads' pages) is cleaned up best effort, by the next load, or
/// by the bucket's lifecycle rule.
/// </para>
/// <para>
/// <b>Ready gate.</b> Until <see cref="PresentationLibraryLoader"/> hands over the stored presentations, every call
/// waits for at most the ready timeout (10 s), then answers <see cref="PresentationErrors.StorageUnavailable"/>.
/// Clean-up of idle items runs at the start of every call instead of on a timer, as in feature 016.
/// </para>
/// </remarks>
/// <param name="storage">The bucket.</param>
/// <param name="writer">Saves the screen state and last-used times behind the requests (research R5).</param>
/// <param name="options">The limits.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="logger">Storage failures are logged here; never page bytes or settings.</param>
/// <param name="readyTimeout">How long a call waits for the library to load; 10 s when not given (tests pass less).</param>
public sealed class PresentationStore(
    IObjectStorage storage,
    PresentationStateWriter writer,
    PresentationOptions options,
    TimeProvider timeProvider,
    ILogger<PresentationStore> logger,
    TimeSpan? readyTimeout = null) : IPresentationStore
{
    /// <summary>How long a call waits for the library to load before answering 503 (research R6).</summary>
    public static readonly TimeSpan DefaultReadyTimeout = TimeSpan.FromSeconds(10);

    private const int CopiesAtOnce = 4;

    private readonly Lock _gate = new();
    private readonly PresentationLimits _limits = options.ToLimits();
    private readonly TimeSpan _readyTimeout = readyTimeout ?? DefaultReadyTimeout;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<Guid, Presentation> _byOwner = [];
    private readonly Dictionary<Guid, PresentationUpload> _uploads = [];

    // Uploads whose pages are being copied into place: out of _uploads, so nobody adds to them, but still counted.
    private readonly Dictionary<Guid, PresentationUpload> _completing = [];
    private readonly PresentationScreen _screen = new();

    // For the catch-up after a deploy (research R6): what this copy changed itself, so a re-read of the bucket made
    // before a change never undoes it.
    private long _changeCount;
    private readonly Dictionary<Guid, long> _completedAtChange = [];
    private readonly HashSet<Guid> _gone = [];
    private DateTimeOffset? _screenSeenAt;

    // Presentations the sweep removed for being unused 7 days, whose objects are still to delete (FR-006). The sweep
    // runs under the lock, so it only notes them; the next CleanUpLater, right after the lock, deletes them.
    private readonly List<Presentation> _expired = [];

    private readonly Lock _cleanUpGate = new();
    private readonly HashSet<Task> _cleanUps = [];

    /// <summary>Whether the stored presentations have been loaded, so calls are answered.</summary>
    public bool IsReady => _ready.Task.IsCompleted;

    /// <summary>
    /// Counts this copy's own completions. The loader reads it before a catch-up's listing, so presentations completed
    /// after the listing aren't taken for removed ones.
    /// </summary>
    public long ChangeCount
    {
        get
        {
            lock (_gate)
            {
                return _changeCount;
            }
        }
    }

    /// <summary>
    /// Takes the presentations and the screen state read from storage at startup, and starts answering calls (research
    /// R6). Called once, by <see cref="PresentationLibraryLoader"/>, which has already resolved duplicates per Speaker.
    /// </summary>
    /// <param name="presentations">The restored presentations.</param>
    /// <param name="screen">
    /// The saved screen state, or <see langword="null"/>. Used only when its presentation was restored and its page is in
    /// range; otherwise nothing is on screen.
    /// </param>
    /// <returns>The screen state afterwards, for the one notification after a load.</returns>
    /// <exception cref="InvalidOperationException">The library was restored already.</exception>
    public ScreenSnapshot RestoreLibrary(IReadOnlyCollection<Presentation> presentations, PresentationScreenRecord? screen = null)
    {
        ScreenSnapshot snapshot;
        lock (_gate)
        {
            if (IsReady)
            {
                throw new InvalidOperationException("The presentation library can be restored only once.");
            }

            foreach (Presentation presentation in presentations)
            {
                _byOwner[presentation.OwnerId] = presentation;
            }

            if (presentations.Count > 0)
            {
                _screen.LibraryChanged();
            }

            _screen.Restore(screen?.ToOnScreen(Find));
            _screenSeenAt = screen?.SavedAt;
            snapshot = ScreenSnapshot.From(_screen);
        }

        _ready.TrySetResult();
        return snapshot;
    }

    /// <summary>The ids this copy knows: in memory, or gone (removed, replaced or swept) since it started.</summary>
    /// <returns>A copy of the ids.</returns>
    public IReadOnlySet<Guid> KnownIds()
    {
        lock (_gate)
        {
            HashSet<Guid> known = [.. _gone];
            known.UnionWith(_byOwner.Values.Select(presentation => presentation.Id));
            return known;
        }
    }

    /// <summary>
    /// Merges what another copy of the API changed during a deploy's overlap, from a re-read of the bucket (research
    /// R6, "Catching up after a deploy"):
    /// <list type="bullet">
    /// <item>presentations found in storage and unknown here are added; per Speaker the newest upload wins;</item>
    /// <item>presentations here whose manifest is gone are removed, unless completed here after the listing;</item>
    /// <item>the saved screen state is adopted when it's newer than this copy's last screen change and still fits.</item>
    /// </list>
    /// </summary>
    /// <param name="found">Readable presentations from manifests this copy didn't know.</param>
    /// <param name="listedIds">The ids of every manifest listed.</param>
    /// <param name="sinceChange"><see cref="ChangeCount"/> read before the listing.</param>
    /// <param name="screen">The saved screen state, or <see langword="null"/>.</param>
    /// <returns>What changed, and which presentations the caller must forget and delete from storage.</returns>
    public LibraryMerge MergeLibrary(
        IReadOnlyCollection<Presentation> found,
        IReadOnlySet<Guid> listedIds,
        long sinceChange,
        PresentationScreenRecord? screen)
    {
        lock (_gate)
        {
            bool libraryChanged = false;
            bool screenChanged = false;
            List<Guid> removed = [];
            List<Presentation> superseded = [];

            foreach (Presentation presentation in found.Where(presentation => !_gone.Contains(presentation.Id) && Find(presentation.Id) is null))
            {
                if (!_byOwner.TryGetValue(presentation.OwnerId, out Presentation? existing) || presentation.UploadedAt > existing.UploadedAt)
                {
                    if (existing is not null)
                    {
                        superseded.Add(existing);
                        _gone.Add(existing.Id);
                        screenChanged |= _screen.Forget(existing.Id);
                    }

                    _byOwner[presentation.OwnerId] = presentation;
                }
                else
                {
                    superseded.Add(presentation);
                    _gone.Add(presentation.Id);
                }

                libraryChanged = true;
            }

            foreach (Presentation presentation in _byOwner.Values.ToList())
            {
                if (!listedIds.Contains(presentation.Id) && _completedAtChange.GetValueOrDefault(presentation.Id) <= sinceChange)
                {
                    _byOwner.Remove(presentation.OwnerId);
                    _gone.Add(presentation.Id);
                    removed.Add(presentation.Id);
                    screenChanged |= _screen.Forget(presentation.Id);
                    libraryChanged = true;
                }
            }

            if (screen is not null && (_screenSeenAt is null || screen.SavedAt > _screenSeenAt))
            {
                OnScreen? adopted = screen.ToOnScreen(Find);
                if (adopted is not null || screen.PresentationId is null)
                {
                    screenChanged |= _screen.Adopt(adopted);
                    _screenSeenAt = screen.SavedAt;
                }
            }

            if (libraryChanged)
            {
                _screen.LibraryChanged();
            }

            return new LibraryMerge(libraryChanged || screenChanged, ScreenSnapshot.From(_screen), removed, superseded);
        }
    }

    /// <summary>
    /// Waits for the best-effort deletions started so far (old pages, uploads' pages). They run after the answer, so
    /// a slow bucket never delays a request; tests wait for them before looking at the bucket.
    /// </summary>
    /// <returns>A task that completes when they have finished, failed or not.</returns>
    public Task WaitForCleanUpAsync()
    {
        lock (_cleanUpGate)
        {
            return Task.WhenAll(_cleanUps.ToList());
        }
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<UploadStartedDto>> StartUploadAsync(PresentationUpload upload, CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<UploadStartedDto>();
        }

        List<string> stray = [];
        StoreOutcome<UploadStartedDto> outcome;
        lock (_gate)
        {
            bool swept = Sweep(stray);
            if (UsedBytesExcluding(upload.OwnerId) >= _limits.MaxTotalBytes)
            {
                outcome = Refuse<UploadStartedDto>(PresentationErrors.ServerFull, swept);
            }
            else
            {
                _uploads[upload.Id] = upload;
                outcome = Done(new UploadStartedDto(upload.Id), swept);
            }
        }

        CleanUpLater("idle uploads", stray);
        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<bool>> AddPageAsync(
        Guid uploadId,
        int pageNumber,
        string? contentType,
        byte[] content,
        Guid callerId,
        CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<bool>();
        }

        List<string> stray = [];
        StoreOutcome<bool>? refused = null;
        string storedType = string.Empty;
        bool swept;
        lock (_gate)
        {
            swept = Sweep(stray);
            if (!TryGetUpload(uploadId, callerId, out PresentationUpload? upload))
            {
                refused = Refuse<bool>(PresentationErrors.UploadNotFound, swept);
            }
            // The owner's current presentation isn't counted: it goes away when this upload completes.
            else if (UsedBytesExcluding(upload.OwnerId) + upload.GrowthIfAdded(pageNumber, content) > _limits.MaxTotalBytes)
            {
                DropUpload(uploadId, stray);
                refused = Refuse<bool>(PresentationErrors.ServerFull, swept);
            }
            else
            {
                Result added = upload.AddPage(pageNumber, contentType, content, _limits, Now);
                if (added.IsFailure)
                {
                    // Any refused page drops the whole upload (016 FR-010a): the device must prepare the file again.
                    DropUpload(uploadId, stray);
                    refused = Refuse<bool>(added.Error, swept);
                }
                else
                {
                    storedType = upload.Received[pageNumber].ContentType;
                }
            }
        }

        CleanUpLater("dropped uploads", stray);
        if (refused is not null)
        {
            return refused;
        }

        // Sending the same page again overwrites it, as the upload's own record does.
        try
        {
            await storage.PutAsync(PresentationKeys.UploadPage(uploadId, pageNumber), content, storedType, cancellationToken);
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "A page of upload {UploadId} couldn't be stored; the upload was dropped.", uploadId);
            List<string> dropped = [];
            lock (_gate)
            {
                DropUpload(uploadId, dropped);
            }

            CleanUpLater("an upload that couldn't be stored", dropped);
            return Unavailable<bool>(swept);
        }

        return Outcome(Result.Success(true), swept);
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<PresentationDto>> CompleteUploadAsync(Guid uploadId, Guid callerId, CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<PresentationDto>();
        }

        // 1. Under the lock: take the upload out, so no page or second completion reaches it, and build the presentation.
        List<string> stray = [];
        StoreOutcome<PresentationDto>? refused = null;
        Presentation? presentation = null;
        IReadOnlyList<string> uploadKeys = [];
        bool swept;
        lock (_gate)
        {
            swept = Sweep(stray);
            if (!TryGetUpload(uploadId, callerId, out PresentationUpload? upload))
            {
                refused = Refuse<PresentationDto>(PresentationErrors.UploadNotFound, swept);
            }
            else
            {
                _uploads.Remove(uploadId);
                uploadKeys = UploadKeys(upload);
                Result<Presentation> completed = upload.Complete(Now);
                if (completed.IsFailure)
                {
                    stray.AddRange(uploadKeys);
                    refused = Refuse<PresentationDto>(completed.Error, swept);
                }
                else
                {
                    _completing[uploadId] = upload;
                    presentation = completed.Value;
                }
            }
        }

        CleanUpLater("idle or incomplete uploads", stray);
        if (refused is not null || presentation is null)
        {
            return refused ?? throw new InvalidOperationException("A completion has neither a refusal nor a presentation.");
        }

        // 2. Outside it: copy the pages into place, then write the manifest, which is the moment it exists.
        try
        {
            await CopyPagesAsync(uploadId, presentation, cancellationToken);

            // Not cancellable: once the pages are in place, a half-written commit would be worse than a late one.
            PresentationManifest manifest = PresentationManifest.From(presentation);
            await storage.PutAsync(PresentationKeys.Manifest(presentation.Id), manifest.ToJson(), PresentationManifest.ContentType, CancellationToken.None);
        }
        catch (Exception failure) when (failure is ObjectStorageException or OperationCanceledException)
        {
            lock (_gate)
            {
                _completing.Remove(uploadId);
            }

            // The manifest first: a write that failed late may still have landed, and pages must never go before it.
            CleanUpLater(
                "an upload that couldn't be completed",
                [PresentationKeys.Manifest(presentation.Id)],
                PresentationKeys.Pages(presentation.Id, presentation.Pages.Count),
                uploadKeys);

            if (failure is OperationCanceledException)
            {
                throw;
            }

            logger.LogWarning(failure, "Upload {UploadId} couldn't be completed in storage; any earlier presentation is kept.", uploadId);
            return Unavailable<PresentationDto>(swept);
        }

        // 3. Under the lock: swap it in, replacing the Speaker's earlier one.
        Presentation? earlier;
        StoreOutcome<PresentationDto> outcome;
        bool cleared = false;
        lock (_gate)
        {
            _completing.Remove(uploadId);
            _completedAtChange[presentation.Id] = ++_changeCount;
            _byOwner.TryGetValue(presentation.OwnerId, out earlier);
            if (earlier is not null)
            {
                _gone.Add(earlier.Id);

                // Replacing the one on screen sends the screens back to black (016 FR-009).
                if (_screen.Forget(earlier.Id))
                {
                    cleared = true;
                    ScreenChanged();
                    writer.QueueScreen(_screen.Current);
                }
            }

            _byOwner[presentation.OwnerId] = presentation;
            _screen.LibraryChanged();
            outcome = Done(PresentationDto.From(presentation), notify: true);
        }

        // 4. Outside it: save a cleared screen before answering, then delete the earlier presentation (manifest, then
        // pages) and the upload's pages.
        if (cleared)
        {
            await writer.FlushScreenAsync(CancellationToken.None);
        }

        if (earlier is not null)
        {
            // The new presentation is committed: from here on, nothing may be cancelled halfway.
            await writer.ForgetAsync(earlier.Id, CancellationToken.None);
            CleanUpLater(
                "a replaced presentation",
                [PresentationKeys.Manifest(earlier.Id)],
                PresentationKeys.Pages(earlier.Id, earlier.Pages.Count));
        }

        CleanUpLater("a completed upload", uploadKeys);
        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<bool>> CancelUploadAsync(Guid uploadId, Guid callerId, CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<bool>();
        }

        List<string> stray = [];
        StoreOutcome<bool> outcome;
        lock (_gate)
        {
            bool swept = Sweep(stray);
            // Another user's upload is left alone, and the answer is the same, so ids can't be probed (016 analysis F1).
            if (TryGetUpload(uploadId, callerId, out _))
            {
                DropUpload(uploadId, stray);
            }

            outcome = Done(true, swept);
        }

        CleanUpLater("a cancelled upload", stray);
        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<bool>> RemoveAsync(Guid presentationId, PresentationCaller caller, CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<bool>();
        }

        // 1. Under the lock: check, and take it off the screens if it's on them (storage-layout "Order on removal").
        List<string> stray = [];
        StoreOutcome<bool>? refused = null;
        Presentation? presentation;
        bool swept;
        bool cleared = false;
        lock (_gate)
        {
            swept = Sweep(stray);
            presentation = Find(presentationId);
            if (presentation is null)
            {
                refused = Refuse<bool>(PresentationErrors.NotFound, swept);
            }
            else if (!PresentationRules.CanControl(presentation, caller))
            {
                refused = Refuse<bool>(PresentationErrors.NotYours, swept);
            }
            else if (_screen.Forget(presentation.Id))
            {
                cleared = true;
                ScreenChanged();
                writer.QueueScreen(_screen.Current);
            }
        }

        CleanUpLater("idle uploads", stray);
        if (refused is not null || presentation is null)
        {
            return refused ?? throw new InvalidOperationException("A removal has neither a refusal nor a presentation.");
        }

        // 2. Outside it, before answering: save the cleared screen, stop any last-used save, then delete the manifest,
        // so a restart can bring back neither the presentation nor it on screen.
        if (cleared)
        {
            await writer.FlushScreenAsync(cancellationToken);
        }

        await writer.ForgetAsync(presentation.Id, cancellationToken);
        try
        {
            await storage.DeleteAsync([PresentationKeys.Manifest(presentation.Id)], cancellationToken);
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "Presentation {PresentationId} couldn't be removed from storage; it is kept.", presentation.Id);
            writer.Unforget(presentation.Id);

            // Kept, but off the screens already: they must hear that.
            return Unavailable<bool>(swept || cleared);
        }

        // 3. Under the lock: forget it. It may have been replaced meanwhile; the newer one stays.
        StoreOutcome<bool> outcome;
        lock (_gate)
        {
            if (_byOwner.TryGetValue(presentation.OwnerId, out Presentation? current) && current.Id == presentation.Id)
            {
                _byOwner.Remove(presentation.OwnerId);
            }

            _gone.Add(presentation.Id);
            if (_screen.Forget(presentation.Id))
            {
                ScreenChanged();
                writer.SaveScreenLater(_screen.Current);
            }

            _screen.LibraryChanged();
            outcome = Done(true, notify: true);
        }

        // 4. After answering: its pages.
        CleanUpLater("a removed presentation", PresentationKeys.Pages(presentation.Id, presentation.Pages.Count));
        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<IReadOnlyList<PresentationDto>>> ListAsync(PresentationCaller caller, CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<IReadOnlyList<PresentationDto>>();
        }

        List<string> stray = [];
        StoreOutcome<IReadOnlyList<PresentationDto>> outcome;
        lock (_gate)
        {
            bool swept = Sweep(stray);
            IReadOnlyList<PresentationDto> visible = _byOwner.Values
                .Where(presentation => caller.IsAdmin || (caller.IsSpeaker && presentation.OwnerId == caller.UserId))
                .OrderByDescending(presentation => presentation.UploadedAt)
                .Select(PresentationDto.From)
                .ToList();
            outcome = Done(visible, swept);
        }

        CleanUpLater("idle uploads", stray);
        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<PresentationPageDto>> GetPageAsync(
        Guid presentationId,
        int pageNumber,
        PresentationCaller caller,
        CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<PresentationPageDto>();
        }

        List<string> stray = [];
        StoreOutcome<PresentationPageDto>? refused = null;
        PresentationPage? page = null;
        bool swept;
        lock (_gate)
        {
            swept = Sweep(stray);
            Presentation? presentation = Find(presentationId);
            if (presentation is null)
            {
                refused = Refuse<PresentationPageDto>(PresentationErrors.NotFound, swept);
            }
            else if (!PresentationRules.CanReadPages(presentation, _screen.Current, caller))
            {
                refused = Refuse<PresentationPageDto>(PresentationErrors.NotYours, swept);
            }
            else if (pageNumber < 1 || pageNumber > presentation.Pages.Count)
            {
                refused = Refuse<PresentationPageDto>(PresentationErrors.PageOutOfRange, swept);
            }
            else
            {
                page = presentation.Pages[pageNumber - 1];
            }
        }

        CleanUpLater("idle uploads", stray);
        if (refused is not null || page is null)
        {
            return refused ?? throw new InvalidOperationException("A page read has neither a refusal nor a page.");
        }

        StoredObject? stored;
        try
        {
            stored = await storage.GetAsync(PresentationKeys.Page(presentationId, pageNumber), cancellationToken);
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "Page {PageNumber} of presentation {PresentationId} couldn't be read.", pageNumber, presentationId);
            return Unavailable<PresentationPageDto>(swept);
        }

        if (stored is null)
        {
            // The manifest says it exists, so a missing page is a storage problem, not a 404 the screens would act on.
            logger.LogWarning("Page {PageNumber} of presentation {PresentationId} is missing from storage.", pageNumber, presentationId);
            return Unavailable<PresentationPageDto>(swept);
        }

        return Outcome(Result.Success(new PresentationPageDto(page.ContentType, stored.Content)), swept);
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<ScreenSnapshot>> ShowAsync(
        Guid presentationId,
        int pageNumber,
        PresentationCaller caller,
        CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<ScreenSnapshot>();
        }

        List<string> stray = [];
        StoreOutcome<ScreenSnapshot> outcome;
        lock (_gate)
        {
            bool swept = Sweep(stray);
            Presentation? presentation = Find(presentationId);
            if (presentation is null)
            {
                outcome = Refuse<ScreenSnapshot>(PresentationErrors.NotFound, swept);
            }
            else
            {
                Result<bool> shown = _screen.Show(presentation, pageNumber, caller);
                if (shown.IsFailure)
                {
                    outcome = Refuse<ScreenSnapshot>(shown.Error, swept);
                }
                else
                {
                    presentation.Touch(Now);
                    writer.ScheduleManifestSave(presentation);
                    if (shown.Value)
                    {
                        // Behind the request: a page turn never waits for storage (research R5).
                        ScreenChanged();
                        writer.SaveScreenLater(_screen.Current);
                    }

                    outcome = Done(ScreenSnapshot.From(_screen), swept || shown.Value);
                }
            }
        }

        CleanUpLater("idle uploads", stray);
        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<ScreenSnapshot>> StopAsync(PresentationCaller caller, CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<ScreenSnapshot>();
        }

        List<string> stray = [];
        StoreOutcome<ScreenSnapshot> outcome;
        bool cleared = false;
        lock (_gate)
        {
            bool swept = Sweep(stray);
            Result<bool> stopped = _screen.Stop(caller);
            if (stopped.IsFailure)
            {
                outcome = Refuse<ScreenSnapshot>(stopped.Error, swept);
            }
            else
            {
                cleared = stopped.Value;
                if (cleared)
                {
                    ScreenChanged();
                    writer.QueueScreen(_screen.Current);
                }

                outcome = Done(ScreenSnapshot.From(_screen), swept || cleared);
            }
        }

        CleanUpLater("idle uploads", stray);
        if (cleared)
        {
            // Saved before answering, so a crash right after can't bring the stopped presentation back (FR-010a).
            await writer.FlushScreenAsync(cancellationToken);
        }

        return outcome;
    }

    /// <inheritdoc />
    public async Task<StoreOutcome<ScreenSnapshot>> GetScreenAsync(CancellationToken cancellationToken)
    {
        if (!await WhenReadyAsync(cancellationToken))
        {
            return NotReady<ScreenSnapshot>();
        }

        List<string> stray = [];
        StoreOutcome<ScreenSnapshot> outcome;
        lock (_gate)
        {
            bool swept = Sweep(stray);
            outcome = Done(ScreenSnapshot.From(_screen), swept);
        }

        CleanUpLater("idle uploads", stray);
        return outcome;
    }

    private DateTimeOffset Now => timeProvider.GetUtcNow();

    // Callers hold the lock. The time of this copy's latest screen change, which a catch-up compares saved states with.
    private void ScreenChanged() => _screenSeenAt = Now;

    private async Task<bool> WhenReadyAsync(CancellationToken cancellationToken)
    {
        if (IsReady)
        {
            return true;
        }

        try
        {
            await _ready.Task.WaitAsync(_readyTimeout, cancellationToken);
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    private async Task CopyPagesAsync(Guid uploadId, Presentation presentation, CancellationToken cancellationToken)
    {
        ParallelOptions parallel = new() { MaxDegreeOfParallelism = CopiesAtOnce, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(presentation.Pages, parallel, async (page, token) =>
            await storage.CopyAsync(
                PresentationKeys.UploadPage(uploadId, page.Number),
                PresentationKeys.Page(presentation.Id, page.Number),
                token));
    }

    /// <summary>
    /// Drops idle uploads, and presentations unused for <c>IdleRemoval</c> except the one on screen (FR-011). The
    /// dropped uploads' pages are added to <paramref name="stray"/>, to delete outside the lock. Returns whether a
    /// presentation went away, so open screens can be told.
    /// </summary>
    private bool Sweep(List<string> stray)
    {
        DateTimeOffset now = Now;

        foreach (Guid uploadId in _uploads.Where(pair => pair.Value.IsIdle(now, _limits.UploadIdle)).Select(pair => pair.Key).ToList())
        {
            DropUpload(uploadId, stray);
        }

        List<Presentation> idle = _byOwner.Values
            .Where(presentation => presentation.IsIdle(now, _limits.IdleRemoval) && _screen.Current?.PresentationId != presentation.Id)
            .ToList();
        foreach (Presentation presentation in idle)
        {
            _byOwner.Remove(presentation.OwnerId);
            _gone.Add(presentation.Id);
            _expired.Add(presentation);
        }

        if (idle.Count == 0)
        {
            return false;
        }

        _screen.LibraryChanged();
        return true;
    }

    private void DropUpload(Guid uploadId, List<string> stray)
    {
        if (_uploads.Remove(uploadId, out PresentationUpload? upload))
        {
            stray.AddRange(UploadKeys(upload));
        }
    }

    private static IReadOnlyList<string> UploadKeys(PresentationUpload upload) =>
        upload.Received.Keys.Select(number => PresentationKeys.UploadPage(upload.Id, number)).ToList();

    /// <summary>
    /// The bytes held by stored presentations, uploads in progress and uploads being completed, leaving out one owner's
    /// stored presentation.
    /// </summary>
    private long UsedBytesExcluding(Guid ownerId) =>
        _byOwner.Values.Where(presentation => presentation.OwnerId != ownerId).Sum(presentation => presentation.TotalBytes)
        + _uploads.Values.Sum(upload => upload.ReceivedBytes)
        + _completing.Values.Sum(upload => upload.ReceivedBytes);

    private bool TryGetUpload(Guid uploadId, Guid callerId, [NotNullWhen(true)] out PresentationUpload? upload)
    {
        // Another user's upload looks the same as a missing one, so upload ids can't be probed.
        if (_uploads.TryGetValue(uploadId, out upload) && upload.UploadedById == callerId)
        {
            return true;
        }

        upload = null;
        return false;
    }

    private Presentation? Find(Guid presentationId) =>
        _byOwner.Values.FirstOrDefault(presentation => presentation.Id == presentationId);

    /// <summary>
    /// Deletes keys after the answer, step by step: a step starts only once the one before succeeded, so pages never
    /// go while their manifest might stay. Failures are logged; the next load or the lifecycle rule finishes the job.
    /// </summary>
    private void CleanUpLater(string what, params IReadOnlyList<string>[] steps)
    {
        // Every call follows a sweep, so this is where the sweep's expired presentations are deleted.
        DeleteExpiredLater();
        if (steps.All(step => step.Count == 0))
        {
            return;
        }

        Track(Task.Run(() => DeleteInOrderAsync(what, steps)));
    }

    /// <summary>
    /// Deletes the presentations the sweep expired: no more last-used saves for them, then the manifest, then the pages.
    /// A failure leaves pages without a manifest, which the next load's orphan repair deletes.
    /// </summary>
    private void DeleteExpiredLater()
    {
        List<Presentation> expired;
        lock (_gate)
        {
            if (_expired.Count == 0)
            {
                return;
            }

            expired = [.. _expired];
            _expired.Clear();
        }

        foreach (Presentation presentation in expired)
        {
            logger.LogInformation("Presentation {PresentationId} was unused for {Days} days and is removed.", presentation.Id, _limits.IdleRemoval.TotalDays);
            Track(Task.Run(async () =>
            {
                await writer.ForgetAsync(presentation.Id, CancellationToken.None);
                await DeleteInOrderAsync(
                    "a presentation unused for too long",
                    [[PresentationKeys.Manifest(presentation.Id)], PresentationKeys.Pages(presentation.Id, presentation.Pages.Count)]);
            }));
        }
    }

    /// <summary>Keeps a background deletion in <see cref="WaitForCleanUpAsync"/> until it has finished.</summary>
    private void Track(Task run)
    {
        lock (_cleanUpGate)
        {
            _cleanUps.Add(run);
        }

        run.ContinueWith(
            finished =>
            {
                lock (_cleanUpGate)
                {
                    _cleanUps.Remove(finished);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private async Task DeleteInOrderAsync(string what, IReadOnlyList<string>[] steps)
    {
        try
        {
            foreach (IReadOnlyList<string> step in steps.Where(step => step.Count > 0))
            {
                // Not the request's token: the answer is already decided, and these deletions keep the bucket tidy.
                await storage.DeleteAsync(step, CancellationToken.None);
            }
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "Couldn't delete the stored objects of {What}; they'll be cleaned up later.", what);
        }
        catch (Exception failure)
        {
            // Nobody awaits this task in production, so anything unexpected is logged rather than lost.
            logger.LogError(failure, "Unexpected failure deleting the stored objects of {What}.", what);
        }
    }

    private StoreOutcome<T> Outcome<T>(Result<T> result, bool notify)
    {
        lock (_gate)
        {
            return new StoreOutcome<T>(result, ScreenSnapshot.From(_screen), notify);
        }
    }

    // Callers already hold the lock.
    private StoreOutcome<T> Done<T>(T value, bool notify) =>
        new(Result.Success(value), ScreenSnapshot.From(_screen), notify);

    // Callers already hold the lock.
    private StoreOutcome<T> Refuse<T>(Error error, bool swept) =>
        new(Result.Failure<T>(error), ScreenSnapshot.From(_screen), swept);

    private StoreOutcome<T> Unavailable<T>(bool swept) => Outcome(Result.Failure<T>(PresentationErrors.StorageUnavailable), swept);

    private StoreOutcome<T> NotReady<T>() => Unavailable<T>(swept: false);
}

/// <summary>What <see cref="PresentationStore.MergeLibrary"/> changed.</summary>
/// <param name="Changed">Whether the library or the screen changed, so open screens must be told.</param>
/// <param name="Snapshot">The screen state afterwards.</param>
/// <param name="Removed">Presentations removed from memory because their manifest is gone.</param>
/// <param name="Superseded">Older presentations of a Speaker who has a newer one: to delete from storage.</param>
public sealed record LibraryMerge(
    bool Changed,
    ScreenSnapshot Snapshot,
    IReadOnlyList<Guid> Removed,
    IReadOnlyList<Presentation> Superseded);
