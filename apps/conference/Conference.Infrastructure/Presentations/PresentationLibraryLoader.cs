using System.Collections.Concurrent;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Conference.Infrastructure.Presentations;

/// <summary>
/// Loads the stored presentations and the screen state into <see cref="PresentationStore"/> when the API starts (feature
/// 018, research R6), in the background: the questions side answers meanwhile, and presentation calls wait for it (up
/// to 10 s).
/// </summary>
/// <remarks>
/// <para>
/// It reads every manifest, keeps the newest per Speaker, reads <c>screen.json</c>, and hands them over; open screens
/// are told once. Then it repairs what a crash can leave behind: the older of two manifests for one Speaker, manifests
/// that can't be read (each deleted with its pages), and page folders with no manifest that are older than an hour.
/// Younger ones are kept, because another copy of the API may be completing an upload during a deploy.
/// </para>
/// <para>
/// <b>Catching up after a deploy.</b> Render runs the old copy and the new one side by side for a short while, so the
/// old one may complete, remove or turn pages after this one loaded. It reads the bucket again 20 s, 60 s and 180 s
/// after the first load, then stops (<see cref="CatchUpAsync"/>).
/// </para>
/// <para>
/// While storage fails, the first load retries after 1, 2, 5, 10 and 30 s, then every 30 s, until it works or the app
/// stops.
/// </para>
/// </remarks>
/// <param name="store">The store to fill.</param>
/// <param name="writer">Told to forget presentations the catch-up removes, so their manifests are never written back.</param>
/// <param name="storage">The bucket.</param>
/// <param name="options">The limits a manifest is checked against.</param>
/// <param name="notifier">Told once after a load that restored anything, and after a catch-up that changed anything.</param>
/// <param name="timeProvider">The clock: the orphans' age, and the waits.</param>
/// <param name="logger">Progress and failures; never page bytes or settings.</param>
/// <param name="retryDelays">The waits between failed loads, the last repeated; the defaults when not given (tests pass zeros).</param>
/// <param name="catchUpTimes">When to read again, counted from the first load; the defaults when not given.</param>
public sealed class PresentationLibraryLoader(
    PresentationStore store,
    PresentationStateWriter writer,
    IObjectStorage storage,
    PresentationOptions options,
    IPresentationChangedNotifier notifier,
    TimeProvider timeProvider,
    ILogger<PresentationLibraryLoader> logger,
    IReadOnlyList<TimeSpan>? retryDelays = null,
    IReadOnlyList<TimeSpan>? catchUpTimes = null) : BackgroundService
{
    /// <summary>The waits between failed attempts; the last one repeats.</summary>
    public static readonly IReadOnlyList<TimeSpan> DefaultRetryDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30)];

    /// <summary>When the bucket is read again after the first load (analysis U1).</summary>
    public static readonly IReadOnlyList<TimeSpan> DefaultCatchUpTimes =
        [TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(180)];

    /// <summary>Page folders without a manifest are deleted only past this age: younger ones may be completing elsewhere.</summary>
    public static readonly TimeSpan OrphanAge = TimeSpan.FromHours(1);

    private const int ReadsAtOnce = 8;

    private readonly IReadOnlyList<TimeSpan> _retryDelays = retryDelays is { Count: > 0 } ? retryDelays : DefaultRetryDelays;
    private readonly IReadOnlyList<TimeSpan> _catchUpTimes = catchUpTimes ?? DefaultCatchUpTimes;
    private readonly PresentationLimits _limits = options.ToLimits();

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Never delay the host's start, even when the storage answers synchronously (memory).
        await Task.Yield();

        for (int attempt = 0; ; attempt++)
        {
            try
            {
                await LoadAsync(stoppingToken);
                break;
            }
            catch (ObjectStorageException failure)
            {
                TimeSpan delay = _retryDelays[Math.Min(attempt, _retryDelays.Count - 1)];
                logger.LogWarning(failure, "Presentations can't be loaded from storage; retrying in {Delay}.", delay);
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
        }

        TimeSpan waited = TimeSpan.Zero;
        foreach (TimeSpan at in _catchUpTimes)
        {
            if (at > waited)
            {
                await Task.Delay(at - waited, timeProvider, stoppingToken);
                waited = at;
            }

            try
            {
                await CatchUpAsync(stoppingToken);
            }
            catch (ObjectStorageException failure)
            {
                logger.LogWarning(failure, "Couldn't read presentations again after starting; the next read tries again.");
            }
        }
    }

    /// <summary>
    /// Reads the bucket again and merges what another copy of the API changed since this one loaded (research R6):
    /// manifests it doesn't know, manifests that are gone, and a newer screen state. Tells open screens once if anything
    /// changed. Run by the schedule after the first load; tests call it directly.
    /// </summary>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <returns>Whether anything changed.</returns>
    /// <exception cref="ObjectStorageException">The bucket couldn't be read; nothing was changed.</exception>
    public async Task<bool> CatchUpAsync(CancellationToken cancellationToken)
    {
        long sinceChange = store.ChangeCount;
        IReadOnlyList<StoredKey> manifestKeys = await storage.ListAsync(PresentationKeys.ManifestsPrefix, cancellationToken);
        HashSet<Guid> listed = [];
        foreach (StoredKey stored in manifestKeys)
        {
            if (PresentationKeys.TryReadManifestId(stored.Key, out Guid id))
            {
                listed.Add(id);
            }
        }

        IReadOnlySet<Guid> known = store.KnownIds();
        Manifests read = await ReadManifestsAsync(
            manifestKeys.Where(stored => PresentationKeys.TryReadManifestId(stored.Key, out Guid id) && !known.Contains(id)).ToList(),
            cancellationToken);
        PresentationScreenRecord? screen = await ReadScreenAsync(cancellationToken);

        LibraryMerge merged = store.MergeLibrary(read.Readable, listed, sinceChange, screen);
        foreach (Guid id in merged.Removed.Concat(merged.Superseded.Select(presentation => presentation.Id)))
        {
            await writer.ForgetAsync(id, cancellationToken);
        }

        try
        {
            await DeleteAsync(merged.Superseded, [], cancellationToken);
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "Couldn't delete replaced presentations; the next load tries again.");
        }

        if (merged.Changed)
        {
            logger.LogInformation("Took over presentation changes made by another copy of the API.");
            await notifier.NotifyAsync(merged.Snapshot, cancellationToken);
        }

        return merged.Changed;
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<StoredKey> manifestKeys = await storage.ListAsync(PresentationKeys.ManifestsPrefix, cancellationToken);
        Manifests read = await ReadManifestsAsync(manifestKeys, cancellationToken);
        PresentationScreenRecord? screen = await ReadScreenAsync(cancellationToken);

        // One per Speaker: a crash between writing a new manifest and deleting the old one leaves two.
        List<Presentation> kept = [];
        List<Presentation> superseded = [];
        foreach (IGrouping<Guid, Presentation> owner in read.Readable.GroupBy(presentation => presentation.OwnerId))
        {
            List<Presentation> newestFirst = owner.OrderByDescending(presentation => presentation.UploadedAt).ToList();
            kept.Add(newestFirst[0]);
            superseded.AddRange(newestFirst.Skip(1));
        }

        ScreenSnapshot snapshot = store.RestoreLibrary(kept, screen);
        logger.LogInformation(
            "Loaded {Count} presentations from storage; {Screen}.",
            kept.Count,
            snapshot.Current is null ? "nothing on screen" : $"page {snapshot.Current.PageNumber} on screen");
        if (kept.Count > 0)
        {
            await notifier.NotifyAsync(snapshot, cancellationToken);
        }

        // Repairs come after the hand-over, so they never delay the first answers. They are best effort: what fails
        // now is found again on the next load.
        await RepairAsync(kept, superseded, read.Broken, manifestKeys, cancellationToken);
    }

    /// <summary>Reads manifests, 8 at a time. Any storage failure fails the whole read.</summary>
    private async Task<Manifests> ReadManifestsAsync(IReadOnlyList<StoredKey> manifestKeys, CancellationToken cancellationToken)
    {
        ConcurrentBag<Presentation> readable = [];
        ConcurrentBag<string> broken = [];
        ParallelOptions parallel = new() { MaxDegreeOfParallelism = ReadsAtOnce, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(manifestKeys, parallel, async (stored, token) =>
        {
            if (!PresentationKeys.TryReadManifestId(stored.Key, out Guid id))
            {
                broken.Add(stored.Key);
                return;
            }

            StoredObject? manifest = await storage.GetAsync(stored.Key, token);
            if (manifest is null)
            {
                return;  // deleted since the listing
            }

            Result<Presentation> restored = PresentationManifest.Read(manifest.Content, _limits);
            if (restored.IsSuccess && restored.Value.Id == id)
            {
                readable.Add(restored.Value);
            }
            else
            {
                broken.Add(stored.Key);
            }
        });

        foreach (string key in broken)
        {
            logger.LogWarning("Stored presentation details {Key} couldn't be read; they are deleted with their pages.", key);
        }

        return new Manifests(readable.ToList(), broken.ToList());
    }

    /// <summary>Reads <c>screen.json</c>; a missing or broken one means nothing on screen.</summary>
    private async Task<PresentationScreenRecord?> ReadScreenAsync(CancellationToken cancellationToken)
    {
        StoredObject? stored = await storage.GetAsync(PresentationKeys.Screen, cancellationToken);
        if (stored is null)
        {
            return null;
        }

        PresentationScreenRecord? record = PresentationScreenRecord.Read(stored.Content);
        if (record is null)
        {
            logger.LogWarning("The saved screen state couldn't be read; nothing is put on screen.");
        }

        return record;
    }

    private async Task RepairAsync(
        IReadOnlyList<Presentation> kept,
        IReadOnlyList<Presentation> superseded,
        IReadOnlyList<string> broken,
        IReadOnlyList<StoredKey> manifestKeys,
        CancellationToken cancellationToken)
    {
        try
        {
            await DeleteAsync(superseded, broken, cancellationToken);

            HashSet<Guid> gone = superseded.Select(presentation => presentation.Id).ToHashSet();
            foreach (string key in broken)
            {
                if (PresentationKeys.TryReadManifestId(key, out Guid id))
                {
                    gone.Add(id);
                }
            }

            HashSet<Guid> keptIds = kept.Select(presentation => presentation.Id).ToHashSet();
            HashSet<string> listed = manifestKeys.Select(stored => stored.Key).ToHashSet(StringComparer.Ordinal);
            DateTimeOffset oldEnough = timeProvider.GetUtcNow() - OrphanAge;
            IReadOnlyList<StoredKey> pages = await storage.ListAsync(PresentationKeys.PresentationsPrefix, cancellationToken);
            List<string> orphans = pages
                .Where(page => PresentationKeys.TryReadPresentationId(page.Key, out Guid id)
                    && !keptIds.Contains(id)
                    && (gone.Contains(id)
                        || (!listed.Contains(PresentationKeys.Manifest(id)) && page.LastModified <= oldEnough)))
                .Select(page => page.Key)
                .ToList();
            if (orphans.Count > 0)
            {
                await storage.DeleteAsync(orphans, cancellationToken);
                logger.LogInformation("Deleted {Count} stored pages that belonged to no presentation.", orphans.Count);
            }
        }
        catch (ObjectStorageException failure)
        {
            logger.LogWarning(failure, "Couldn't tidy stored presentations; the next load tries again.");
        }
    }

    /// <summary>Deletes presentations' manifests (and broken ones), then their pages: never pages before a manifest.</summary>
    private async Task DeleteAsync(IReadOnlyList<Presentation> presentations, IReadOnlyList<string> brokenManifests, CancellationToken cancellationToken)
    {
        List<string> manifests = [.. brokenManifests, .. presentations.Select(presentation => PresentationKeys.Manifest(presentation.Id))];
        if (manifests.Count == 0)
        {
            return;
        }

        await storage.DeleteAsync(manifests, cancellationToken);
        logger.LogWarning("Deleted {Count} stored presentation details that were broken or replaced.", manifests.Count);

        List<string> pages = presentations.SelectMany(presentation => PresentationKeys.Pages(presentation.Id, presentation.Pages.Count)).ToList();
        if (pages.Count > 0)
        {
            await storage.DeleteAsync(pages, cancellationToken);
        }
    }

    /// <summary>What a read of manifests found.</summary>
    /// <param name="Readable">Presentations whose manifest could be read and checked.</param>
    /// <param name="Broken">Keys of manifests that couldn't be read or checked.</param>
    private sealed record Manifests(IReadOnlyList<Presentation> Readable, IReadOnlyList<string> Broken);
}
