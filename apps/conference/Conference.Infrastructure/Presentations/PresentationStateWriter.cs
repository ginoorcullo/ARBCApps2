using System.Threading.Channels;
using Conference.Domain.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Conference.Infrastructure.Presentations;

/// <summary>
/// Saves what's on screen (<c>screen.json</c>) and presentations' last-used times (their manifests) behind the
/// requests, so a page turn never waits for storage (feature 018, research R5).
/// </summary>
/// <remarks>
/// <para>
/// <b>The screen.</b> Only the newest state is kept; a burst of page turns makes at most one write in flight and one
/// waiting. Clearing the screen (stop, removal or replacement of what's on screen) is written through
/// <see cref="SaveScreenNowAsync"/>, which the request awaits for at most 2 seconds: a crash right after a stop must
/// not bring the stopped presentation back (FR-010a), and a slow bucket must not hold the screens up (FR-009).
/// </para>
/// <para>
/// <b>Last-used times.</b> A manifest is rewritten only when its saved <c>lastUsedAt</c> is more than an hour old.
/// Seven days of idle time don't need minute precision, and this keeps a talk to about one write.
/// </para>
/// <para>
/// Failures are logged and retried after 1, 2, 5, 10 and 30 s, then every 30 s; they never reach a request. Stopping
/// the host writes whatever is still pending (a deploy keeps the exact page).
/// </para>
/// </remarks>
/// <param name="storage">The bucket.</param>
/// <param name="timeProvider">The clock: when each state was set, and the hour rule.</param>
/// <param name="logger">Failures; never page bytes or settings.</param>
/// <param name="nowLimit">How long <see cref="SaveScreenNowAsync"/> waits; 2 s when not given (tests pass less).</param>
/// <param name="retryDelays">The waits after failures, the last repeated; the defaults when not given.</param>
public sealed class PresentationStateWriter(
    IObjectStorage storage,
    TimeProvider timeProvider,
    ILogger<PresentationStateWriter> logger,
    TimeSpan? nowLimit = null,
    IReadOnlyList<TimeSpan>? retryDelays = null) : BackgroundService
{
    /// <summary>How long a request waits for a cleared screen to be saved (analysis I1).</summary>
    public static readonly TimeSpan DefaultNowLimit = TimeSpan.FromSeconds(2);

    /// <summary>A manifest's last-used time is saved again only once it has moved by more than this.</summary>
    public static readonly TimeSpan LastUsedPrecision = TimeSpan.FromHours(1);

    private readonly TimeSpan _nowLimit = nowLimit ?? DefaultNowLimit;
    private readonly IReadOnlyList<TimeSpan> _retryDelays = retryDelays is { Count: > 0 } ? retryDelays : PresentationLibraryLoader.DefaultRetryDelays;

    private readonly Lock _gate = new();
    private readonly Channel<bool> _wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    // One write of each kind at a time: the screen's newest state wins, and Forget can wait out a manifest write.
    // Never disposed on purpose: a flush may still be finishing when the host disposes the writer, and SemaphoreSlim
    // holds nothing that needs disposing unless its wait handle is used.
    private readonly SemaphoreSlim _screenWrite = new(1, 1);
    private readonly SemaphoreSlim _manifestWrite = new(1, 1);

    private long _sequence;
    private long _savedSequence;
    private PendingScreen? _pendingScreen;
    private readonly Dictionary<Guid, PresentationManifest> _pendingManifests = [];
    private readonly Dictionary<Guid, DateTimeOffset> _savedLastUsed = [];
    private readonly HashSet<Guid> _forgotten = [];

    /// <summary>Queues the screen state to be saved soon. Never waits; the newest state wins.</summary>
    /// <param name="current">What's on screen now.</param>
    public void SaveScreenLater(OnScreen? current)
    {
        QueueScreen(current);
        Wake();
    }

    /// <summary>
    /// Saves the screen state before returning, for at most the time limit (2 s). A write still running then carries on
    /// in the background, and a failure is retried there. Never throws.
    /// </summary>
    /// <param name="current">What's on screen now (usually nothing).</param>
    /// <param name="cancellationToken">The request's token; cancelling only stops the waiting.</param>
    /// <returns>A task that completes after the write, its first failure, or the time limit.</returns>
    public async Task SaveScreenNowAsync(OnScreen? current, CancellationToken cancellationToken)
    {
        QueueScreen(current);
        await FlushScreenAsync(cancellationToken);
    }

    /// <summary>
    /// Records the newest screen state without writing it. The store calls it under its own lock, so states are queued in
    /// the order they happened; then it calls <see cref="FlushScreenAsync"/> or lets the loop write it.
    /// </summary>
    /// <param name="current">What's on screen now.</param>
    public void QueueScreen(OnScreen? current)
    {
        lock (_gate)
        {
            _pendingScreen = new PendingScreen(++_sequence, PresentationScreenRecord.From(current, timeProvider.GetUtcNow()));
        }
    }

    /// <summary>
    /// Writes the newest queued screen state before returning, for at most the time limit (2 s); see
    /// <see cref="SaveScreenNowAsync"/>. A newer state queued meanwhile is the one written: the newest always wins.
    /// </summary>
    /// <param name="cancellationToken">The request's token; cancelling only stops the waiting.</param>
    /// <returns>A task that completes after the write, its first failure, or the time limit.</returns>
    public async Task FlushScreenAsync(CancellationToken cancellationToken)
    {
        Task<bool> attempt = WriteScreenAsync(CancellationToken.None);
        try
        {
            if (!await attempt.WaitAsync(_nowLimit, timeProvider, cancellationToken))
            {
                logger.LogWarning("The screen state couldn't be saved yet; retrying in the background.");
            }
        }
        catch (TimeoutException)
        {
            logger.LogWarning("Saving the screen state took longer than {Limit}; it carries on in the background.", _nowLimit);
        }
        catch (OperationCanceledException)
        {
            // The caller gave up waiting; the write carries on.
        }
    }

    /// <summary>
    /// Queues a manifest rewrite when the presentation's last use has moved more than an hour past the saved one. Call it
    /// right after <see cref="Presentation.Touch"/>, under the store's lock, so the details read are consistent.
    /// </summary>
    /// <param name="presentation">The presentation just used.</param>
    public void ScheduleManifestSave(Presentation presentation)
    {
        lock (_gate)
        {
            if (_forgotten.Contains(presentation.Id))
            {
                return;
            }

            // Until a save is seen, the manifest is taken to hold the upload time: at worst one extra write.
            DateTimeOffset saved = _savedLastUsed.GetValueOrDefault(presentation.Id, presentation.UploadedAt);
            if (presentation.LastUsedAt - saved <= LastUsedPrecision)
            {
                return;
            }

            _pendingManifests[presentation.Id] = PresentationManifest.From(presentation);
        }

        Wake();
    }

    /// <summary>
    /// Drops a presentation's pending manifest save and refuses later ones, waiting for one in flight, so a removed or
    /// replaced presentation's manifest is never written back after it was deleted. Call it before deleting the manifest.
    /// </summary>
    /// <param name="presentationId">The presentation going away.</param>
    /// <param name="cancellationToken">Cancels the wait for a write in flight.</param>
    /// <returns>A task that completes once no manifest write for it can happen any more.</returns>
    public async Task ForgetAsync(Guid presentationId, CancellationToken cancellationToken)
    {
        await _manifestWrite.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                _forgotten.Add(presentationId);
                _pendingManifests.Remove(presentationId);
                _savedLastUsed.Remove(presentationId);
            }
        }
        finally
        {
            _manifestWrite.Release();
        }
    }

    /// <summary>Undoes <see cref="ForgetAsync"/> for a presentation that stays after all (its removal failed).</summary>
    /// <param name="presentationId">The presentation that stays.</param>
    public void Unforget(Guid presentationId)
    {
        lock (_gate)
        {
            _forgotten.Remove(presentationId);
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            if (failures == 0)
            {
                await _wake.Reader.ReadAsync(stoppingToken);
            }
            else
            {
                await Task.Delay(_retryDelays[Math.Min(failures - 1, _retryDelays.Count - 1)], timeProvider, stoppingToken);
            }

            bool screenSaved = await WriteScreenAsync(stoppingToken);
            bool manifestsSaved = await WriteManifestsAsync(stoppingToken);
            failures = screenSaved && manifestsSaved ? 0 : failures + 1;
        }
    }

    /// <summary>Stops the loop, then writes whatever is still pending, within the host's shutdown time.</summary>
    /// <param name="cancellationToken">Signals that the host's shutdown time is up.</param>
    /// <returns>A task that completes when the pending state is written or the time is up.</returns>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        try
        {
            bool screenSaved = await WriteScreenAsync(cancellationToken);
            bool manifestsSaved = await WriteManifestsAsync(cancellationToken);
            if (!screenSaved || !manifestsSaved)
            {
                logger.LogWarning("Some presentation state couldn't be saved before stopping.");
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Stopping before all presentation state was saved.");
        }
    }

    private void Wake() => _wake.Writer.TryWrite(true);

    /// <summary>Writes the newest pending screen state, if it's newer than what was saved.</summary>
    /// <returns>Whether nothing is left to write.</returns>
    private async Task<bool> WriteScreenAsync(CancellationToken cancellationToken)
    {
        await _screenWrite.WaitAsync(cancellationToken);
        try
        {
            PendingScreen? next;
            lock (_gate)
            {
                next = _pendingScreen is { } pending && pending.Sequence > _savedSequence ? pending : null;
            }

            if (next is null)
            {
                return true;
            }

            // Not cancellable once started: a half-done write helps nobody, and the bucket's timeout bounds it.
            await storage.PutAsync(PresentationKeys.Screen, next.Record.ToJson(), PresentationScreenRecord.ContentType, CancellationToken.None);
            lock (_gate)
            {
                _savedSequence = Math.Max(_savedSequence, next.Sequence);
                if (_pendingScreen?.Sequence == next.Sequence)
                {
                    _pendingScreen = null;
                }
            }

            return true;
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "The screen state couldn't be saved; retrying.");
            Wake();
            return false;
        }
        finally
        {
            _screenWrite.Release();
        }
    }

    /// <summary>Writes the pending manifests.</summary>
    /// <returns>Whether nothing is left to write.</returns>
    private async Task<bool> WriteManifestsAsync(CancellationToken cancellationToken)
    {
        await _manifestWrite.WaitAsync(cancellationToken);
        try
        {
            List<PresentationManifest> pending;
            lock (_gate)
            {
                pending = _pendingManifests.Values.ToList();
            }

            bool allSaved = true;
            foreach (PresentationManifest manifest in pending)
            {
                try
                {
                    await storage.PutAsync(PresentationKeys.Manifest(manifest.Id), manifest.ToJson(), PresentationManifest.ContentType, CancellationToken.None);
                    lock (_gate)
                    {
                        _savedLastUsed[manifest.Id] = manifest.LastUsedAt;
                        // A newer one queued meanwhile stays pending.
                        if (_pendingManifests.TryGetValue(manifest.Id, out PresentationManifest? current) && ReferenceEquals(current, manifest))
                        {
                            _pendingManifests.Remove(manifest.Id);
                        }
                    }
                }
                catch (ObjectStorageException failure)
                {
                    logger.LogWarning(failure, "The last use of presentation {PresentationId} couldn't be saved; retrying.", manifest.Id);
                    allSaved = false;
                }
            }

            return allSaved;
        }
        finally
        {
            _manifestWrite.Release();
        }
    }

    /// <summary>A screen state waiting to be written, numbered so an older one never overwrites a newer one.</summary>
    private sealed record PendingScreen(long Sequence, PresentationScreenRecord Record);
}
