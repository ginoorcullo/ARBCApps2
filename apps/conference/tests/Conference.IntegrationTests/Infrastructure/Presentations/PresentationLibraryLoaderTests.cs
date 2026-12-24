using System.Text;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Presentations;
using Conference.Domain.References;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conference.IntegrationTests.Infrastructure.Presentations;

/// <summary>
/// Loading the stored presentations after a restart, and repairing what a crash leaves behind (feature 018, research
/// R6). A restart is a new store and loader on the same in-memory bucket. No Docker.
/// </summary>
public class PresentationLibraryLoaderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly PresentationOptions Options = new();
    private static readonly PresentationLimits Limits = Options.ToLimits();
    private static readonly PresentationCaller Admin = new(Guid.NewGuid(), AccessId.Admin);
    private static readonly CancellationToken None = CancellationToken.None;

    // Set in SetUp, before every test.
    private FixedTimeProvider clock = null!;
    private InMemoryObjectStorage bucket = null!;
    private List<IDisposable> owned = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new FixedTimeProvider(Start);
        bucket = new InMemoryObjectStorage(clock);
        owned = [];
    }

    [TearDown]
    public void TearDown() => owned.ForEach(disposable => disposable.Dispose());

    private PresentationStateWriter NewWriter(IObjectStorage storage)
    {
        PresentationStateWriter writer = new(storage, clock, NullLogger<PresentationStateWriter>.Instance, TimeSpan.FromSeconds(2), [TimeSpan.FromMilliseconds(5)]);
        owned.Add(writer);
        return writer;
    }

    private PresentationStore NewStore(IObjectStorage? storage = null, PresentationStateWriter? writer = null, TimeSpan? readyTimeout = null) =>
        new(storage ?? bucket, writer ?? NewWriter(storage ?? bucket), Options, clock, NullLogger<PresentationStore>.Instance, readyTimeout);

    /// <summary>One copy of the API: a store, its writer and its loader on one bucket.</summary>
    private sealed record Copy(PresentationStore Store, PresentationLibraryLoader Loader, PresentationStateWriter Writer);

    /// <summary>One copy of the API on the bucket. Nothing is started.</summary>
    private Copy NewCopy(
        RecordingPresentationNotifier? notifier = null,
        IObjectStorage? storage = null,
        IReadOnlyList<TimeSpan>? catchUpTimes = null,
        TimeSpan? readyTimeout = null)
    {
        PresentationStateWriter writer = NewWriter(storage ?? bucket);
        PresentationStore store = NewStore(storage, writer, readyTimeout);
        PresentationLibraryLoader loader = new(
            store,
            writer,
            storage ?? bucket,
            Options,
            notifier ?? new RecordingPresentationNotifier(),
            clock,
            NullLogger<PresentationLibraryLoader>.Instance,
            [TimeSpan.FromMilliseconds(5)],
            catchUpTimes ?? []);
        owned.Add(loader);
        return new Copy(store, loader, writer);
    }

    /// <summary>
    /// Starts a copy as the host does (writer, then loader) and waits until the loader has finished: no catch-up
    /// unless asked.
    /// </summary>
    private async Task<Copy> StartCopyAsync(
        RecordingPresentationNotifier? notifier = null,
        IObjectStorage? storage = null,
        Func<Task>? whileLoading = null,
        IReadOnlyList<TimeSpan>? catchUpTimes = null)
    {
        Copy copy = NewCopy(notifier, storage, catchUpTimes);
        await copy.Writer.StartAsync(None);
        await copy.Loader.StartAsync(None);
        if (whileLoading is not null)
        {
            await whileLoading();
        }

        // ExecuteTask is set once StartAsync has run.
        await copy.Loader.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));
        return copy;
    }

    private async Task<PresentationStore> RestartAsync(
        RecordingPresentationNotifier? notifier = null,
        IObjectStorage? storage = null,
        Func<Task>? whileLoading = null) =>
        (await StartCopyAsync(notifier, storage, whileLoading)).Store;

    private static byte[] Jpeg(int size)
    {
        byte[] bytes = new byte[Math.Max(size, 3)];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        bytes[^1] = (byte)size;
        return bytes;
    }

    /// <summary>Uploads through a store, as the API does, so the bucket holds what a real completion writes.</summary>
    private async Task<PresentationDto> UploadAsync(PresentationStore store, Guid owner, int pages, bool byAdmin = false)
    {
        PresentationUpload upload = PresentationUpload.Start(
            owner, "Maria Santos", byAdmin ? Admin.UserId : owner, byAdmin, "talk.pdf", pages, Limits, clock.GetUtcNow()).Value;
        Guid uploadId = (await store.StartUploadAsync(upload, None)).Result.Value.UploadId;
        for (int number = 1; number <= pages; number++)
        {
            await store.AddPageAsync(uploadId, number, PictureKind.Jpeg, Jpeg(10 + number), upload.UploadedById, None);
        }

        PresentationDto done = (await store.CompleteUploadAsync(uploadId, upload.UploadedById, None)).Result.Value;
        await store.WaitForCleanUpAsync();
        return done;
    }

    /// <summary>Writes a presentation straight into the bucket: pages, then manifest.</summary>
    private async Task<Presentation> StoreDirectlyAsync(Guid owner, int pages = 1)
    {
        PresentationUpload upload = PresentationUpload.Start(owner, "Ana Reyes", owner, false, "deck.pdf", pages, Limits, clock.GetUtcNow()).Value;
        for (int number = 1; number <= pages; number++)
        {
            upload.AddPage(number, PictureKind.Jpeg, Jpeg(20), Limits, clock.GetUtcNow());
        }

        Presentation presentation = upload.Complete(clock.GetUtcNow()).Value;
        foreach (string page in PresentationKeys.Pages(presentation.Id, pages))
        {
            await bucket.PutAsync(page, Jpeg(20), PictureKind.Jpeg, None);
        }

        await bucket.PutAsync(PresentationKeys.Manifest(presentation.Id), PresentationManifest.From(presentation).ToJson(), PresentationManifest.ContentType, None);
        return presentation;
    }

    [Test]
    public async Task AfterARestart_EveryPresentationComesBack_WithItsDetailsAndPages()
    {
        PresentationStore before = NewStore();
        before.RestoreLibrary([]);
        Guid speakerA = Guid.NewGuid();
        Guid speakerB = Guid.NewGuid();
        PresentationDto a = await UploadAsync(before, speakerA, 3);
        clock.Advance(TimeSpan.FromMinutes(5));
        PresentationDto b = await UploadAsync(before, speakerB, 1, byAdmin: true);

        PresentationStore after = await RestartAsync();
        IReadOnlyList<PresentationDto> listed = (await after.ListAsync(Admin, None)).Result.Value;
        byte[] secondPage = (await after.GetPageAsync(a.Id, 2, Admin, None)).Result.Value.Content;

        Assert.Multiple(() =>
        {
            Assert.That(after.IsReady, Is.True);
            Assert.That(listed, Is.EqualTo(new[] { b, a }), "same ids, owners, names, files, sizes, times and who uploaded");
            Assert.That(secondPage, Is.EqualTo(Jpeg(12)));
        });
    }

    [Test]
    public async Task ALoadThatRestoredSomething_NotifiesOnce_AndAnEmptyOneDoesnt()
    {
        RecordingPresentationNotifier empty = new();
        await RestartAsync(empty);

        await StoreDirectlyAsync(Guid.NewGuid());
        RecordingPresentationNotifier one = new();
        PresentationStore store = await RestartAsync(one);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(empty.Sent, Is.Empty);
            Assert.That(one.Sent, Has.Count.EqualTo(1));
            Assert.That(one.Sent.Single().InstanceId, Is.EqualTo((await store.GetScreenAsync(None)).Snapshot.InstanceId));
        });
    }

    [Test]
    public async Task TwoPresentationsForOneSpeaker_KeepsTheNewest_AndDeletesTheOther()
    {
        Guid speaker = Guid.NewGuid();
        Presentation older = await StoreDirectlyAsync(speaker, pages: 2);
        clock.Advance(TimeSpan.FromMinutes(1));
        Presentation newer = await StoreDirectlyAsync(speaker);

        PresentationStore store = await RestartAsync();

        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await store.ListAsync(Admin, None)).Result.Value.Single().Id, Is.EqualTo(newer.Id));
            Assert.That(bucket.Keys, Is.EquivalentTo(new[] { PresentationKeys.Manifest(newer.Id), PresentationKeys.Page(newer.Id, 1) }));
            Assert.That(bucket.Keys.Where(key => key.Contains(older.Id.ToString("D"), StringComparison.Ordinal)), Is.Empty);
        });
    }

    [Test]
    public async Task ABrokenManifest_IsDeletedWithItsPages_AndTheOthersStillLoad()
    {
        Presentation good = await StoreDirectlyAsync(Guid.NewGuid());
        Guid brokenId = Guid.NewGuid();
        await bucket.PutAsync(PresentationKeys.Manifest(brokenId), Encoding.UTF8.GetBytes("{ not json"), PresentationManifest.ContentType, None);
        await bucket.PutAsync(PresentationKeys.Page(brokenId, 1), Jpeg(20), PictureKind.Jpeg, None);
        await bucket.PutAsync("manifests/stray.json", Encoding.UTF8.GetBytes("{}"), PresentationManifest.ContentType, None);

        PresentationStore store = await RestartAsync();

        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await store.ListAsync(Admin, None)).Result.Value.Single().Id, Is.EqualTo(good.Id));
            Assert.That(bucket.Keys, Is.EquivalentTo(new[] { PresentationKeys.Manifest(good.Id), PresentationKeys.Page(good.Id, 1) }));
        });
    }

    [Test]
    public async Task PagesWithoutAManifest_AreDeletedOnlyOnceTheyAreAnHourOld()
    {
        Guid old = Guid.NewGuid();
        await bucket.PutAsync(PresentationKeys.Page(old, 1), Jpeg(20), PictureKind.Jpeg, None);
        clock.Advance(TimeSpan.FromMinutes(61));
        Guid young = Guid.NewGuid();
        await bucket.PutAsync(PresentationKeys.Page(young, 1), Jpeg(20), PictureKind.Jpeg, None);
        await bucket.PutAsync(PresentationKeys.UploadPage(Guid.NewGuid(), 1), Jpeg(20), PictureKind.Jpeg, None);

        await RestartAsync();

        Assert.That(bucket.Keys, Has.Count.EqualTo(2));
        Assert.That(bucket.Keys, Does.Contain(PresentationKeys.Page(young, 1)), "may be completing in another copy of the API");
        Assert.That(bucket.Keys, Does.Not.Contain(PresentationKeys.Page(old, 1)));
    }

    [Test]
    public async Task StorageFailingAtFirst_IsRetried_UntilTheLoadWorks()
    {
        Presentation stored = await StoreDirectlyAsync(Guid.NewGuid());
        FlakyObjectStorage flaky = new(bucket);
        flaky.FailEverything();

        PresentationStore store = await RestartAsync(storage: flaky, whileLoading: async () =>
        {
            await Task.Delay(50);
            flaky.Heal();
        });

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(flaky.Calls.Count(call => call.Operation == StorageOperation.List && call.Key == PresentationKeys.ManifestsPrefix), Is.GreaterThan(1), "retried");
            Assert.That(store.IsReady, Is.True);
            Assert.That((await store.ListAsync(Admin, None)).Result.Value.Single().Id, Is.EqualTo(stored.Id));
        });
    }

    [Test]
    public async Task WhileStorageFails_CallsAnswerStorageUnavailable()
    {
        FlakyObjectStorage flaky = new(bucket);
        flaky.FailEverything();
        (PresentationStore store, PresentationLibraryLoader loader, _) = NewCopy(storage: flaky, readyTimeout: TimeSpan.FromMilliseconds(20));
        await loader.StartAsync(None);

        StoreOutcome<IReadOnlyList<PresentationDto>> listed = await store.ListAsync(Admin, None);
        await loader.StopAsync(None);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(store.IsReady, Is.False);
        });
    }

    // Feature 018, User Story 2: a talk carries on through a restart (research R6).

    private static async Task<OnScreenDto?> OnScreenAsync(PresentationStore store) => (await store.GetScreenAsync(None)).Snapshot.Current;

    [Test]
    public async Task AfterARestartMidTalk_TheSamePageIsOnScreen_AtRevisionOne_WithANewInstance()
    {
        Copy before = await StartCopyAsync();
        PresentationDto talk = await UploadAsync(before.Store, Guid.NewGuid(), 5);
        await before.Store.ShowAsync(talk.Id, 2, Admin, None);
        ScreenSnapshot onPage3 = (await before.Store.ShowAsync(talk.Id, 3, Admin, None)).Snapshot;
        await before.Writer.StopAsync(None);  // as on Render's stop signal

        RecordingPresentationNotifier told = new();
        PresentationStore after = await RestartAsync(told);
        ScreenSnapshot restored = (await after.GetScreenAsync(None)).Snapshot;

        Assert.Multiple(() =>
        {
            Assert.That(restored.Current, Is.EqualTo(onPage3.Current), "the same presentation and page");
            Assert.That(restored.Revision, Is.EqualTo(1));
            Assert.That(restored.InstanceId, Is.Not.EqualTo(onPage3.InstanceId));
            Assert.That(told.Sent.Single().Current?.PageNumber, Is.EqualTo(3), "screens are told once, with the restored page");
        });
    }

    [Test]
    public async Task AStoppedTalk_StaysStoppedAfterARestart()
    {
        Copy before = await StartCopyAsync();
        PresentationDto talk = await UploadAsync(before.Store, Guid.NewGuid(), 5);
        await before.Store.ShowAsync(talk.Id, 3, Admin, None);
        await before.Store.StopAsync(Admin, None);

        PresentationStore after = await RestartAsync();

        Assert.That(await OnScreenAsync(after), Is.Null);
    }

    [TestCase(6, Description = "past the last page")]
    [TestCase(0, Description = "before the first page")]
    public async Task ASavedPageThatNoLongerFits_PutsNothingOnScreen(int page)
    {
        Presentation stored = await StoreDirectlyAsync(Guid.NewGuid(), pages: 5);
        await bucket.PutAsync(PresentationKeys.Screen, new PresentationScreenRecord(stored.Id, page, Start).ToJson(), PresentationScreenRecord.ContentType, None);

        PresentationStore after = await RestartAsync();

        Assert.That(await OnScreenAsync(after), Is.Null);
    }

    [Test]
    public async Task ASavedScreenNamingARemovedPresentation_OrBrokenText_PutsNothingOnScreen()
    {
        await bucket.PutAsync(PresentationKeys.Screen, new PresentationScreenRecord(Guid.NewGuid(), 1, Start).ToJson(), PresentationScreenRecord.ContentType, None);
        PresentationStore afterRemoved = await RestartAsync();
        await bucket.PutAsync(PresentationKeys.Screen, Encoding.UTF8.GetBytes("{ broken"), PresentationScreenRecord.ContentType, None);
        PresentationStore afterBroken = await RestartAsync();

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await OnScreenAsync(afterRemoved), Is.Null);
            Assert.That(await OnScreenAsync(afterBroken), Is.Null);
        });
    }

    [Test]
    public async Task CatchingUp_TakesOverWhatTheOldCopyDidAfterTheNewOneLoaded()
    {
        Guid speakerA = Guid.NewGuid();
        Guid speakerB = Guid.NewGuid();
        Copy old = await StartCopyAsync();
        PresentationDto toRemove = await UploadAsync(old.Store, speakerA, 2);
        RecordingPresentationNotifier told = new();
        Copy fresh = await StartCopyAsync(told);

        // The old copy keeps serving for a while: an upload, a removal, a page turn.
        clock.Advance(TimeSpan.FromSeconds(5));
        PresentationDto uploaded = await UploadAsync(old.Store, speakerB, 6);
        await old.Store.RemoveAsync(toRemove.Id, Admin, None);
        await old.Store.ShowAsync(uploaded.Id, 5, Admin, None);
        await old.Writer.StopAsync(None);

        bool changed = await fresh.Loader.CatchUpAsync(None);
        IReadOnlyList<PresentationDto> listed = (await fresh.Store.ListAsync(Admin, None)).Result.Value;

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(changed, Is.True);
            Assert.That(listed, Is.EqualTo(new[] { uploaded }), "the upload is there, the removed one isn't");
            Assert.That((await OnScreenAsync(fresh.Store))?.PageNumber, Is.EqualTo(5));
            Assert.That((await OnScreenAsync(fresh.Store))?.PresentationId, Is.EqualTo(uploaded.Id));
            Assert.That(told.Sent, Has.Count.EqualTo(2), "once after the load, once after the catch-up");
        });
    }

    [Test]
    public async Task CatchingUp_NeverUndoesALaterChangeMadeHere()
    {
        Copy old = await StartCopyAsync();
        PresentationDto talk = await UploadAsync(old.Store, Guid.NewGuid(), 6);
        Copy fresh = await StartCopyAsync();

        clock.Advance(TimeSpan.FromSeconds(5));
        await old.Store.ShowAsync(talk.Id, 2, Admin, None);
        await old.Writer.StopAsync(None);
        clock.Advance(TimeSpan.FromSeconds(5));
        await fresh.Store.ShowAsync(talk.Id, 4, Admin, None);  // newer, but not saved yet: its writer is behind
        PresentationDto completedHere = await UploadAsync(fresh.Store, Guid.NewGuid(), 1);

        await fresh.Loader.CatchUpAsync(None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await OnScreenAsync(fresh.Store))?.PageNumber, Is.EqualTo(4));
            Assert.That((await fresh.Store.ListAsync(Admin, None)).Result.Value.Select(p => p.Id), Does.Contain(completedHere.Id));
        });
    }

    // Feature 018, User Story 3: the 7 days survive restarts (FR-006).

    [Test]
    public async Task AfterARestart_TheWeekCountsFromTheLastSavedUse_NotFromTheUpload()
    {
        Copy before = await StartCopyAsync();
        PresentationDto talk = await UploadAsync(before.Store, Guid.NewGuid(), 2);
        clock.Advance(TimeSpan.FromDays(3));
        await before.Store.ShowAsync(talk.Id, 1, Admin, None);  // a use, saved to the manifest (more than an hour later)
        await before.Store.StopAsync(Admin, None);              // off screen, so the sweep may take it later
        await before.Writer.StopAsync(None);

        PresentationStore after = await RestartAsync();
        clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromHours(1));
        IReadOnlyList<PresentationDto> tenDaysAfterUpload = (await after.ListAsync(Admin, None)).Result.Value;
        clock.Advance(TimeSpan.FromHours(1));
        IReadOnlyList<PresentationDto> aWeekAfterUse = (await after.ListAsync(Admin, None)).Result.Value;
        await after.WaitForCleanUpAsync();

        Assert.Multiple(() =>
        {
            Assert.That(tenDaysAfterUpload.Single().Id, Is.EqualTo(talk.Id), "used on day 3, so kept until day 10");
            Assert.That(aWeekAfterUse, Is.Empty);
            Assert.That(bucket.Keys.Where(key => key.Contains(talk.Id.ToString("D"), StringComparison.Ordinal)), Is.Empty);
        });
    }

    [Test]
    public async Task CatchingUp_ReadsThreeTimes_ThenStops()
    {
        FlakyObjectStorage counting = new(bucket);
        await StartCopyAsync(storage: counting, catchUpTimes: [TimeSpan.Zero, TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(20)]);
        int ManifestLists() => counting.Calls.Count(call => call.Operation == StorageOperation.List && call.Key == PresentationKeys.ManifestsPrefix);
        int afterSchedule = ManifestLists();

        await Task.Delay(200);

        Assert.Multiple(() =>
        {
            Assert.That(afterSchedule, Is.EqualTo(4), "the load, then three catch-ups");
            Assert.That(ManifestLists(), Is.EqualTo(afterSchedule), "nothing after the third");
        });
    }
}
