using System.Diagnostics;
using Conference.Application.Abstractions;
using Conference.Application.Presentations;
using Conference.Domain.Common;
using Conference.Domain.Presentations;
using Conference.Domain.References;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conference.IntegrationTests.Infrastructure.Presentations;

/// <summary>
/// The real store on an in-memory bucket: replacing, limits, clean-up and parallel calls (feature 016, research R3,
/// R15), and since feature 018 what it writes to storage and how it answers when storage fails. No Docker.
/// </summary>
public class PresentationStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid SpeakerA = Guid.NewGuid();
    private static readonly Guid SpeakerB = Guid.NewGuid();
    private static readonly PresentationCaller CallerA = new(SpeakerA, AccessId.Speaker);
    private static readonly PresentationCaller CallerB = new(SpeakerB, AccessId.Speaker);
    private static readonly PresentationCaller Admin = new(Guid.NewGuid(), AccessId.Admin);
    private static readonly CancellationToken None = CancellationToken.None;

    // Set in SetUp, before every test.
    private FixedTimeProvider clock = null!;
    private InMemoryObjectStorage bucket = null!;
    private FlakyObjectStorage storage = null!;
    private PresentationStateWriter writer = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new FixedTimeProvider(Start);
        bucket = new InMemoryObjectStorage(clock);
        storage = new FlakyObjectStorage(bucket);
        writer = NewWriter(storage);
    }

    [TearDown]
    public void TearDown() => writer.Dispose();

    /// <summary>A writer whose loop isn't running: "later" saves wait, "now" saves write at once.</summary>
    private PresentationStateWriter NewWriter(IObjectStorage on, TimeSpan? nowLimit = null) =>
        new(on, clock, NullLogger<PresentationStateWriter>.Instance, nowLimit ?? TimeSpan.FromSeconds(2), [TimeSpan.FromMilliseconds(5)]);

    /// <summary>A store on this test's bucket, already loaded (empty).</summary>
    private PresentationStore NewStore(PresentationOptions? options = null)
    {
        PresentationStore store = NotLoadedStore(options);
        store.RestoreLibrary([]);
        return store;
    }

    private PresentationStore NotLoadedStore(PresentationOptions? options = null, TimeSpan? readyTimeout = null, IObjectStorage? on = null, PresentationStateWriter? with = null) =>
        new(on ?? storage, with ?? writer, options ?? new PresentationOptions(), clock, NullLogger<PresentationStore>.Instance, readyTimeout);

    private static byte[] Jpeg(int size = 16)
    {
        byte[] bytes = new byte[Math.Max(size, 3)];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        return bytes;
    }

    private PresentationUpload NewUpload(Guid owner, int pages, PresentationOptions? options = null, Guid? uploadedBy = null) =>
        PresentationUpload.Start(owner, "Maria Santos", uploadedBy ?? owner, uploadedBy is not null, "talk.pdf", pages, (options ?? new PresentationOptions()).ToLimits(), clock.GetUtcNow()).Value;

    private static async Task<Guid> StartAsync(PresentationStore store, PresentationUpload upload) =>
        (await store.StartUploadAsync(upload, None)).Result.Value.UploadId;

    private static async Task<Result<bool>> AddAsync(PresentationStore store, Guid uploadId, int number, byte[] bytes, Guid callerId, string? type = PictureKind.Jpeg) =>
        (await store.AddPageAsync(uploadId, number, type, bytes, callerId, None)).Result;

    /// <summary>Uploads <paramref name="pageBytes"/>-byte pages for every page of <paramref name="upload"/> and completes.</summary>
    private static async Task<PresentationDto> UploadAsync(PresentationStore store, PresentationUpload upload, int pageBytes = 16)
    {
        Guid uploadId = await StartAsync(store, upload);
        for (int number = 1; number <= upload.PageCount; number++)
        {
            Assert.That((await AddAsync(store, uploadId, number, Jpeg(pageBytes), upload.UploadedById)).IsSuccess, Is.True, $"page {number}");
        }

        return (await store.CompleteUploadAsync(uploadId, upload.UploadedById, None)).Result.Value;
    }

    [Test]
    public async Task FullFlow_StartAddComplete_ListsThePresentation_AndNotifies()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 2));
        await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);
        await AddAsync(store, uploadId, 2, Jpeg(), SpeakerA);

        StoreOutcome<PresentationDto> completed = await store.CompleteUploadAsync(uploadId, SpeakerA, None);
        IReadOnlyList<PresentationDto> forA = (await store.ListAsync(CallerA, None)).Result.Value;
        IReadOnlyList<PresentationDto> forB = (await store.ListAsync(CallerB, None)).Result.Value;
        IReadOnlyList<PresentationDto> forAdmin = (await store.ListAsync(Admin, None)).Result.Value;

        Assert.Multiple(() =>
        {
            Assert.That(completed.Result.IsSuccess, Is.True);
            Assert.That(completed.Notify, Is.True);
            Assert.That(completed.Snapshot.LibraryRevision, Is.EqualTo(1));
            Assert.That(forA.Single().Id, Is.EqualTo(completed.Result.Value.Id));
            Assert.That(forB, Is.Empty, "a Speaker sees only their own");
            Assert.That(forAdmin, Has.Count.EqualTo(1), "an Admin sees all");
        });
    }

    [Test]
    public async Task Replacing_KeepsTheOldOneUntilComplete()
    {
        PresentationStore store = NewStore();
        PresentationDto first = await UploadAsync(store, NewUpload(SpeakerA, 2));
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 1));
        await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);

        Assert.That((await store.ListAsync(CallerA, None)).Result.Value.Single().Id, Is.EqualTo(first.Id), "still the first while uploading");

        PresentationDto replaced = (await store.CompleteUploadAsync(uploadId, SpeakerA, None)).Result.Value;

        Assert.That((await store.ListAsync(CallerA, None)).Result.Value.Single().Id, Is.EqualTo(replaced.Id));
        Assert.That((await store.GetPageAsync(first.Id, 1, CallerA, None)).Result.Error, Is.EqualTo(PresentationErrors.NotFound));
    }

    [Test]
    public async Task Replacing_ThePresentationOnScreen_ClearsTheScreen()
    {
        PresentationStore store = NewStore();
        PresentationDto first = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.ShowAsync(first.Id, 2, CallerA, None);

        await UploadAsync(store, NewUpload(SpeakerA, 1));

        Assert.That((await store.GetScreenAsync(None)).Result.Value.Current, Is.Null);
    }

    [Test]
    public async Task Removing_ThePresentationOnScreen_ClearsTheScreen_AndOnlyTheOwnerOrAnAdminMayRemove()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.ShowAsync(talk.Id, 1, CallerA, None);

        Result<bool> byB = (await store.RemoveAsync(talk.Id, CallerB, None)).Result;
        StoreOutcome<bool> removed = await store.RemoveAsync(talk.Id, Admin, None);
        Result<bool> again = (await store.RemoveAsync(talk.Id, Admin, None)).Result;

        Assert.Multiple(() =>
        {
            Assert.That(byB.Error, Is.EqualTo(PresentationErrors.NotYours));
            Assert.That(removed.Notify, Is.True);
            Assert.That(removed.Snapshot.Current, Is.Null);
            Assert.That(again.Error, Is.EqualTo(PresentationErrors.NotFound));
        });
    }

    [Test]
    public async Task ServerFull_AtTheTotal_ButAReplacementCountsOnlyTheNewUpload()
    {
        PresentationOptions small = new() { MaxBytesPerPage = 100, MaxBytesPerPresentation = 200, MaxTotalBytes = 300 };
        PresentationStore store = NewStore(small);
        await UploadAsync(store, NewUpload(SpeakerA, 2, small), pageBytes: 100);  // 200 held by A

        Guid bUpload = await StartAsync(store, NewUpload(SpeakerB, 2, small));
        await AddAsync(store, bUpload, 1, Jpeg(100), SpeakerB);  // 300 in all
        Result<bool> over = await AddAsync(store, bUpload, 2, Jpeg(1), SpeakerB);
        Result<bool> afterDrop = await AddAsync(store, bUpload, 1, Jpeg(), SpeakerB);

        // A replaces their own 200: only the new pages count, so 200 more fits beside nothing else.
        Guid aUpload = await StartAsync(store, NewUpload(SpeakerA, 2, small));
        Result<bool> aFirst = await AddAsync(store, aUpload, 1, Jpeg(100), SpeakerA);
        Result<bool> aSecond = await AddAsync(store, aUpload, 2, Jpeg(100), SpeakerA);

        Assert.Multiple(() =>
        {
            Assert.That(over.Error, Is.EqualTo(PresentationErrors.ServerFull));
            Assert.That(afterDrop.Error, Is.EqualTo(PresentationErrors.UploadNotFound), "a refusal drops the upload");
            Assert.That(aFirst.IsSuccess, Is.True);
            Assert.That(aSecond.IsSuccess, Is.True);
        });
    }

    [Test]
    public async Task StartUpload_WhenAlreadyFull_IsRefused_ExceptForTheOwnerWhoseOwnMakesTheDifference()
    {
        PresentationOptions small = new() { MaxBytesPerPage = 100, MaxBytesPerPresentation = 300, MaxTotalBytes = 300 };
        PresentationStore store = NewStore(small);
        await UploadAsync(store, NewUpload(SpeakerA, 3, small), pageBytes: 100);  // full

        Result<UploadStartedDto> byB = (await store.StartUploadAsync(NewUpload(SpeakerB, 1, small), None)).Result;
        Result<UploadStartedDto> byA = (await store.StartUploadAsync(NewUpload(SpeakerA, 1, small), None)).Result;

        Assert.Multiple(() =>
        {
            Assert.That(byB.Error, Is.EqualTo(PresentationErrors.ServerFull));
            Assert.That(byA.IsSuccess, Is.True, "A's own presentation isn't counted");
        });
    }

    [Test]
    public async Task EveryKindOfRefusedPage_DropsTheUpload_AndFreesItsBytes()
    {
        PresentationStore store = NewStore();
        (int Number, string? Type, byte[] Bytes)[] refusals =
        [
            (0, PictureKind.Jpeg, Jpeg()),                       // out of range
            (1, PictureKind.Jpeg, "%PDF"u8.ToArray()),           // not a picture
            (1, PictureKind.Jpeg, Jpeg(4_194_305)),              // page too large
        ];

        foreach ((int number, string? type, byte[] bytes) in refusals)
        {
            Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 2));
            await AddAsync(store, uploadId, 2, Jpeg(1000), SpeakerA);

            Assert.That((await AddAsync(store, uploadId, number, bytes, SpeakerA, type)).IsFailure, Is.True);
            Assert.That((await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA)).Error, Is.EqualTo(PresentationErrors.UploadNotFound));
        }

        PresentationOptions tight = new() { MaxBytesPerPage = 1000, MaxBytesPerPresentation = 1000, MaxTotalBytes = 1000 };
        PresentationStore exact = NewStore(tight);
        Assert.That((await exact.StartUploadAsync(NewUpload(SpeakerB, 1, tight), None)).Result.IsSuccess, Is.True, "nothing left over from dropped uploads");
    }

    [Test]
    public async Task FailedComplete_DropsTheUpload()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 2));
        await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);

        Result<PresentationDto> completed = (await store.CompleteUploadAsync(uploadId, SpeakerA, None)).Result;
        Result<bool> afterwards = await AddAsync(store, uploadId, 2, Jpeg(), SpeakerA);

        Assert.Multiple(() =>
        {
            Assert.That(completed.Error, Is.EqualTo(PresentationErrors.UploadIncomplete));
            Assert.That(afterwards.Error, Is.EqualTo(PresentationErrors.UploadNotFound));
        });
    }

    [Test]
    public async Task AnotherUsersUpload_LooksMissing_AndCancellingItDoesNothing()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 1));

        Result<bool> byB = await AddAsync(store, uploadId, 1, Jpeg(), SpeakerB);
        Result<bool> cancelByB = (await store.CancelUploadAsync(uploadId, SpeakerB, None)).Result;
        Result<bool> byA = await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);

        Assert.Multiple(() =>
        {
            Assert.That(byB.Error, Is.EqualTo(PresentationErrors.UploadNotFound));
            Assert.That(cancelByB.IsSuccess, Is.True);
            Assert.That(byA.IsSuccess, Is.True, "still there for its owner");
        });
    }

    [Test]
    public async Task AnAdminsUpload_BelongsToTheSpeaker_ButOnlyTheAdminContinuesIt()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 1, uploadedBy: Admin.UserId));

        Result<bool> bySpeaker = await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);
        Result<bool> byAdmin = await AddAsync(store, uploadId, 1, Jpeg(), Admin.UserId);
        PresentationDto done = (await store.CompleteUploadAsync(uploadId, Admin.UserId, None)).Result.Value;

        Assert.Multiple(() =>
        {
            Assert.That(bySpeaker.Error, Is.EqualTo(PresentationErrors.UploadNotFound));
            Assert.That(byAdmin.IsSuccess, Is.True);
            Assert.That(done.OwnerId, Is.EqualTo(SpeakerA));
            Assert.That(done.UploadedByAdmin, Is.True);
        });
    }

    [Test]
    public async Task AnUploadIdleForItsLimit_IsDropped()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 2));

        clock.Advance(TimeSpan.FromMinutes(10));

        Assert.That((await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA)).Error, Is.EqualTo(PresentationErrors.UploadNotFound));
    }

    [Test]
    public async Task APresentationIdlePastItsLimit_IsSwept_ButNeverWhileOnScreen()
    {
        PresentationOptions options = new() { IdleRemovalHours = 24 };
        PresentationStore store = NewStore(options);
        PresentationDto idleOne = await UploadAsync(store, NewUpload(SpeakerA, 1, options));
        PresentationDto onScreen = await UploadAsync(store, NewUpload(SpeakerB, 1, options));
        await store.ShowAsync(onScreen.Id, 1, CallerB, None);

        clock.Advance(TimeSpan.FromHours(23));
        Assert.That((await store.GetScreenAsync(None)).Notify, Is.False, "nothing swept yet");

        clock.Advance(TimeSpan.FromHours(1));
        StoreOutcome<ScreenSnapshot> afterSweep = await store.GetScreenAsync(None);
        Result<PresentationPageDto> idlePage = (await store.GetPageAsync(idleOne.Id, 1, Admin, None)).Result;
        Result<PresentationPageDto> onScreenPage = (await store.GetPageAsync(onScreen.Id, 1, Admin, None)).Result;

        Assert.Multiple(() =>
        {
            Assert.That(afterSweep.Notify, Is.True);
            Assert.That(idlePage.Error, Is.EqualTo(PresentationErrors.NotFound));
            Assert.That(onScreenPage.IsSuccess, Is.True);
        });
    }

    [Test]
    public async Task ShowingAndTurning_KeepAPresentationFromBeingSwept()
    {
        PresentationOptions options = new() { IdleRemovalHours = 24 };
        PresentationStore store = NewStore(options);
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2, options));
        clock.Advance(TimeSpan.FromHours(20));
        await store.ShowAsync(talk.Id, 1, CallerA, None);
        await store.StopAsync(CallerA, None);

        clock.Advance(TimeSpan.FromHours(20));

        Assert.That((await store.GetPageAsync(talk.Id, 1, CallerA, None)).Result.IsSuccess, Is.True);
    }

    [Test]
    public async Task GetPage_ASpeakerReadsAnothersOnlyWhileOnScreen_AndGetsTheBytesSent()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2), pageBytes: 40);

        Assert.That((await store.GetPageAsync(talk.Id, 1, CallerB, None)).Result.Error, Is.EqualTo(PresentationErrors.NotYours));

        await store.ShowAsync(talk.Id, 1, CallerA, None);
        Result<PresentationPageDto> second = (await store.GetPageAsync(talk.Id, 2, CallerB, None)).Result;
        Result<PresentationPageDto> third = (await store.GetPageAsync(talk.Id, 3, CallerA, None)).Result;

        Assert.Multiple(() =>
        {
            Assert.That(second.Value.Content, Is.EqualTo(Jpeg(40)));
            Assert.That(second.Value.ContentType, Is.EqualTo(PictureKind.Jpeg));
            Assert.That(third.Error, Is.EqualTo(PresentationErrors.PageOutOfRange));
        });
    }

    [Test]
    public async Task Notify_OnlyWhenTheScreenOrLibraryChanged()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));

        bool started = (await store.ShowAsync(talk.Id, 1, CallerA, None)).Notify;
        bool samePage = (await store.ShowAsync(talk.Id, 1, CallerA, None)).Notify;
        bool refused = (await store.ShowAsync(talk.Id, 2, CallerB, None)).Notify;
        bool stopped = (await store.StopAsync(CallerA, None)).Notify;
        bool nothingOnScreen = (await store.StopAsync(CallerA, None)).Notify;
        bool read = (await store.ListAsync(CallerA, None)).Notify;

        Assert.Multiple(() =>
        {
            Assert.That(started, Is.True, "started");
            Assert.That(samePage, Is.False, "same page again");
            Assert.That(refused, Is.False, "refused");
            Assert.That(stopped, Is.True, "stopped");
            Assert.That(nothingOnScreen, Is.False, "nothing on screen");
            Assert.That(read, Is.False, "a read");
        });
    }

    [Test]
    public async Task InstanceId_IsStableForOneStore_AndNewForAnother()
    {
        PresentationStore store = NewStore();
        Guid first = (await store.GetScreenAsync(None)).Snapshot.InstanceId;
        Guid again = (await store.GetScreenAsync(None)).Snapshot.InstanceId;
        Guid another = (await NewStore().GetScreenAsync(None)).Snapshot.InstanceId;

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(first));
            Assert.That(another, Is.Not.EqualTo(first));
        });
    }

    [Test]
    public async Task ParallelPages_KeepTheByteTotalExact()
    {
        PresentationOptions options = new() { MaxBytesPerPage = 1000, MaxBytesPerPresentation = 50_000, MaxTotalBytes = 50_000, MaxPages = 50 };
        PresentationStore store = NewStore(options);
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 50, options));

        await Parallel.ForEachAsync(Enumerable.Range(1, 50), async (number, _) =>
            await AddAsync(store, uploadId, number, Jpeg(1000), SpeakerA));

        PresentationDto done = (await store.CompleteUploadAsync(uploadId, SpeakerA, None)).Result.Value;
        Result<UploadStartedDto> another = (await store.StartUploadAsync(NewUpload(SpeakerB, 1, options), None)).Result;

        Assert.Multiple(() =>
        {
            Assert.That(done.PageCount, Is.EqualTo(50));
            Assert.That(done.TotalBytes, Is.EqualTo(50_000));
            Assert.That(another.Error, Is.EqualTo(PresentationErrors.ServerFull), "exactly full");
        });
    }

    // Feature 018: what reaches the bucket, and in which order (contracts/storage-layout.md "Rules").

    [Test]
    public async Task Complete_WritesUploadPages_ThenCopiesThemIntoPlace_ThenTheManifestLast_AndTidiesTheUpload()
    {
        PresentationStore store = NewStore();
        PresentationUpload upload = NewUpload(SpeakerA, 2);

        PresentationDto done = await UploadAsync(store, upload);
        await store.WaitForCleanUpAsync();

        List<StorageCall> writes = storage.Calls.Where(call => call.Operation is StorageOperation.Put or StorageOperation.Copy).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(writes.Take(2), Is.EqualTo(new[]
            {
                new StorageCall(StorageOperation.Put, PresentationKeys.UploadPage(upload.Id, 1)),
                new StorageCall(StorageOperation.Put, PresentationKeys.UploadPage(upload.Id, 2)),
            }));
            Assert.That(writes.Skip(2).Take(2).Select(call => call.Key), Is.EquivalentTo(PresentationKeys.Pages(done.Id, 2)));
            Assert.That(writes.Last(), Is.EqualTo(new StorageCall(StorageOperation.Put, PresentationKeys.Manifest(done.Id))), "the manifest last");
            Assert.That(bucket.Keys, Is.EquivalentTo(PresentationKeys.Pages(done.Id, 2).Append(PresentationKeys.Manifest(done.Id))), "uploads/ is empty again");
        });
    }

    [Test]
    public async Task Replacing_DeletesTheEarlierManifestAndPages()
    {
        PresentationStore store = NewStore();
        PresentationDto first = await UploadAsync(store, NewUpload(SpeakerA, 2));

        PresentationDto second = await UploadAsync(store, NewUpload(SpeakerA, 1));
        await store.WaitForCleanUpAsync();

        List<StorageCall> deletes = storage.Calls.Where(call => call.Operation == StorageOperation.Delete).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(bucket.Keys, Is.EquivalentTo(new[] { PresentationKeys.Manifest(second.Id), PresentationKeys.Page(second.Id, 1) }));
            Assert.That(
                deletes.FindIndex(call => call.Key == PresentationKeys.Manifest(first.Id)),
                Is.LessThan(deletes.FindIndex(call => call.Key == PresentationKeys.Page(first.Id, 1))),
                "the manifest before its pages");
        });
    }

    [Test]
    public async Task APageThatCantBeStored_IsStorageUnavailable_AndDropsTheUpload()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 2));
        storage.Fail(StorageOperation.Put, PresentationKeys.UploadsPrefix);

        StoreOutcome<bool> failed = await store.AddPageAsync(uploadId, 1, PictureKind.Jpeg, Jpeg(), SpeakerA, None);
        storage.Heal();
        Result<bool> retry = await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);

        Assert.Multiple(() =>
        {
            Assert.That(failed.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(failed.Notify, Is.False);
            Assert.That(retry.Error, Is.EqualTo(PresentationErrors.UploadNotFound), "the device starts again");
        });
    }

    [TestCase(StorageOperation.Copy)]
    [TestCase(StorageOperation.Put)]
    public async Task ACompletionThatCantBeStored_IsStorageUnavailable_AndKeepsTheEarlierPresentation(StorageOperation failing)
    {
        PresentationStore store = NewStore();
        PresentationDto earlier = await UploadAsync(store, NewUpload(SpeakerA, 2), pageBytes: 30);
        PresentationUpload upload = NewUpload(SpeakerA, 1);
        Guid uploadId = await StartAsync(store, upload);
        await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);
        storage.Fail(failing, failing == StorageOperation.Copy ? PresentationKeys.PresentationsPrefix : PresentationKeys.ManifestsPrefix);

        StoreOutcome<PresentationDto> failed = await store.CompleteUploadAsync(uploadId, SpeakerA, None);
        storage.Heal();
        await store.WaitForCleanUpAsync();

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(failed.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(failed.Notify, Is.False);
            Assert.That((await store.ListAsync(CallerA, None)).Result.Value.Single().Id, Is.EqualTo(earlier.Id));
            Assert.That((await store.GetPageAsync(earlier.Id, 2, CallerA, None)).Result.Value.Content, Is.EqualTo(Jpeg(30)));
            Assert.That(bucket.Keys, Is.EquivalentTo(PresentationKeys.Pages(earlier.Id, 2).Append(PresentationKeys.Manifest(earlier.Id))), "nothing of the failed one is left");
        });
    }

    [Test]
    public async Task Remove_WhenTheManifestCantBeDeleted_IsStorageUnavailable_AndKeepsIt()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 1));
        storage.Fail(StorageOperation.Delete, PresentationKeys.ManifestsPrefix);

        StoreOutcome<bool> failed = await store.RemoveAsync(talk.Id, CallerA, None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(failed.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(failed.Notify, Is.False);
            Assert.That((await store.ListAsync(CallerA, None)).Result.Value.Single().Id, Is.EqualTo(talk.Id));
        });
    }

    [Test]
    public async Task Remove_DeletesTheManifestBeforeAnswering_AndThePagesAfter()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.WaitForCleanUpAsync();
        storage.ClearCalls();

        StoreOutcome<bool> removed = await store.RemoveAsync(talk.Id, CallerA, None);
        bool manifestGoneOnAnswer = !bucket.Keys.Contains(PresentationKeys.Manifest(talk.Id));
        await store.WaitForCleanUpAsync();

        Assert.Multiple(() =>
        {
            Assert.That(removed.Result.IsSuccess, Is.True);
            Assert.That(manifestGoneOnAnswer, Is.True);
            Assert.That(storage.Calls.First(), Is.EqualTo(new StorageCall(StorageOperation.Delete, PresentationKeys.Manifest(talk.Id))));
            Assert.That(bucket.Keys, Is.Empty);
        });
    }

    [Test]
    public async Task APageThatCantBeRead_OrIsMissing_IsStorageUnavailable()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));
        storage.Fail(StorageOperation.Get, PresentationKeys.Page(talk.Id, 1));
        await bucket.DeleteAsync([PresentationKeys.Page(talk.Id, 2)], None);

        StoreOutcome<PresentationPageDto> failing = await store.GetPageAsync(talk.Id, 1, CallerA, None);
        StoreOutcome<PresentationPageDto> missing = await store.GetPageAsync(talk.Id, 2, CallerA, None);

        Assert.Multiple(() =>
        {
            Assert.That(failing.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(missing.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable), "never a 404 the screens would act on");
        });
    }

    [Test]
    public async Task AFailingTidyUp_StillAnswersSuccess()
    {
        PresentationStore store = NewStore();
        PresentationDto first = await UploadAsync(store, NewUpload(SpeakerA, 1));
        storage.Fail(StorageOperation.Delete);

        StoreOutcome<PresentationDto> replaced = await store.CompleteUploadAsync(
            await StartAndFillAsync(store, NewUpload(SpeakerA, 1)), SpeakerA, None);
        Guid cancelled = await StartAndFillAsync(store, NewUpload(SpeakerB, 1));
        StoreOutcome<bool> cancel = await store.CancelUploadAsync(cancelled, SpeakerB, None);
        await store.WaitForCleanUpAsync();

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(replaced.Result.IsSuccess, Is.True);
            Assert.That(cancel.Result.IsSuccess, Is.True);
            Assert.That((await store.ListAsync(CallerA, None)).Result.Value.Single().Id, Is.Not.EqualTo(first.Id));
        });
    }

    [Test]
    public async Task Cancel_DeletesTheUploadsPages()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAndFillAsync(store, NewUpload(SpeakerA, 2));

        await store.CancelUploadAsync(uploadId, SpeakerA, None);
        await store.WaitForCleanUpAsync();

        Assert.That(bucket.Keys, Is.Empty);
    }

    [Test]
    public async Task BeforeTheLibraryIsLoaded_CallsWait_ThenAnswerStorageUnavailable()
    {
        PresentationStore store = NotLoadedStore(readyTimeout: TimeSpan.FromMilliseconds(50));

        StoreOutcome<IReadOnlyList<PresentationDto>> list = await store.ListAsync(Admin, None);
        StoreOutcome<ScreenSnapshot> screen = await store.GetScreenAsync(None);
        StoreOutcome<UploadStartedDto> start = await store.StartUploadAsync(NewUpload(SpeakerA, 1), None);

        Assert.Multiple(() =>
        {
            Assert.That(store.IsReady, Is.False);
            Assert.That(list.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(screen.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(start.Result.Error, Is.EqualTo(PresentationErrors.StorageUnavailable));
            Assert.That(list.Notify || screen.Notify || start.Notify, Is.False);
        });
    }

    [Test]
    public async Task ACallWaitingForTheLoad_IsAnsweredOnceItArrives()
    {
        PresentationStore store = NotLoadedStore(readyTimeout: TimeSpan.FromSeconds(30));

        Task<StoreOutcome<ScreenSnapshot>> waiting = store.GetScreenAsync(None);
        bool answeredEarly = waiting.IsCompleted;
        store.RestoreLibrary([]);
        StoreOutcome<ScreenSnapshot> screen = await waiting;

        Assert.Multiple(() =>
        {
            Assert.That(answeredEarly, Is.False);
            Assert.That(screen.Result.IsSuccess, Is.True);
            Assert.That(() => store.RestoreLibrary([]), Throws.InvalidOperationException, "only once");
        });
    }

    // Feature 018, User Story 2: what's on screen is saved (research R5 "Ordering").

    private async Task<PresentationScreenRecord?> StoredScreenAsync()
    {
        StoredObject? stored = await bucket.GetAsync(PresentationKeys.Screen, None);
        return stored is null ? null : PresentationScreenRecord.Read(stored.Content);
    }

    /// <summary>A loaded store whose bucket can hang, with its own writer (2 s limit unless given).</summary>
    private (PresentationStore Store, BlockingObjectStorage Blocking, PresentationStateWriter Writer) HangingStore(TimeSpan? nowLimit = null)
    {
        BlockingObjectStorage hanging = new(bucket);
        PresentationStateWriter hangingWriter = NewWriter(hanging, nowLimit);
        PresentationStore store = NotLoadedStore(on: hanging, with: hangingWriter);
        store.RestoreLibrary([]);
        return (store, hanging, hangingWriter);
    }

    [Test]
    public async Task APageTurn_NeverWaitsForStorage()
    {
        (PresentationStore store, BlockingObjectStorage hanging, PresentationStateWriter hangingWriter) = HangingStore();
        using PresentationStateWriter _ = hangingWriter;
        await hangingWriter.StartAsync(None);
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 3));
        hanging.Block();

        Task<StoreOutcome<ScreenSnapshot>> shown = store.ShowAsync(talk.Id, 1, CallerA, None);
        Task<StoreOutcome<ScreenSnapshot>> turned = store.ShowAsync(talk.Id, 2, CallerA, None);
        bool bothAnswered = Task.WaitAll([shown, turned], TimeSpan.FromSeconds(1));
        hanging.Release();

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(bothAnswered, Is.True, "a turn doesn't wait for the bucket");
            Assert.That((await turned).Snapshot.Current?.PageNumber, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task AStop_HasSavedNothingOnScreen_ByTheTimeItAnswers()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 3));
        await store.ShowAsync(talk.Id, 2, CallerA, None);

        await store.StopAsync(CallerA, None);
        PresentationScreenRecord? saved = await StoredScreenAsync();

        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.Not.Null);
            Assert.That(saved?.PresentationId, Is.Null);
        });
    }

    [Test]
    public async Task AStop_WhenStorageHangs_StillAnswersWithinTheLimit_WithTheScreenCleared()
    {
        (PresentationStore store, BlockingObjectStorage hanging, PresentationStateWriter hangingWriter) = HangingStore(TimeSpan.FromMilliseconds(200));
        using PresentationStateWriter _ = hangingWriter;
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 3));
        await store.ShowAsync(talk.Id, 2, CallerA, None);
        hanging.Block();

        Stopwatch waited = Stopwatch.StartNew();
        StoreOutcome<ScreenSnapshot> stopped = await store.StopAsync(CallerA, None);
        waited.Stop();
        hanging.Release();

        Assert.Multiple(() =>
        {
            Assert.That(waited.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)), "FR-009: the screens hear within 2 s");
            Assert.That(stopped.Result.IsSuccess, Is.True);
            Assert.That(stopped.Notify, Is.True);
            Assert.That(stopped.Snapshot.Current, Is.Null);
        });
    }

    [Test]
    public async Task RemovingThePresentationOnScreen_SavesTheClearedScreen_BeforeDeletingTheManifest()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.ShowAsync(talk.Id, 2, CallerA, None);
        storage.ClearCalls();

        await store.RemoveAsync(talk.Id, CallerA, None);

        List<StorageCall> calls = storage.Calls.ToList();
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(
                calls.IndexOf(new StorageCall(StorageOperation.Put, PresentationKeys.Screen)),
                Is.LessThan(calls.IndexOf(new StorageCall(StorageOperation.Delete, PresentationKeys.Manifest(talk.Id)))).And.Not.Negative);
            Assert.That((await StoredScreenAsync())?.PresentationId, Is.Null);
        });
    }

    [Test]
    public async Task ATurnFollowedByAStop_NeverEndsWithTheTurnSaved()
    {
        await writer.StartAsync(None);
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 3));

        await store.ShowAsync(talk.Id, 1, CallerA, None);
        await store.ShowAsync(talk.Id, 3, CallerA, None);
        await store.StopAsync(CallerA, None);
        await Task.Delay(200);
        await writer.StopAsync(None);

        Assert.That((await StoredScreenAsync())?.PresentationId, Is.Null);
    }

    [Test]
    public async Task ReplacingThePresentationOnScreen_SavesTheClearedScreen()
    {
        PresentationStore store = NewStore();
        PresentationDto first = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.ShowAsync(first.Id, 2, CallerA, None);

        await UploadAsync(store, NewUpload(SpeakerA, 1));

        Assert.That((await StoredScreenAsync())?.PresentationId, Is.Null);
    }

    [Test]
    public void RestoringTheLibrary_PutsTheSavedPageBackOnScreen_OnlyWhenItStillFits()
    {
        Presentation talk = NewPresentation(SpeakerA, pages: 5);
        PresentationScreenRecord saved = new(talk.Id, 4, Start);

        PresentationStore fits = NotLoadedStore();
        ScreenSnapshot restored = fits.RestoreLibrary([talk], saved);
        PresentationStore pastTheEnd = NotLoadedStore();
        ScreenSnapshot tooFar = pastTheEnd.RestoreLibrary([talk], saved with { PageNumber = 6 });
        PresentationStore unknown = NotLoadedStore();
        ScreenSnapshot missing = unknown.RestoreLibrary([], saved);

        Assert.Multiple(() =>
        {
            Assert.That(restored.Current, Is.EqualTo(new OnScreenDto(talk.Id, SpeakerA, "Maria Santos", 4, 5)));
            Assert.That(restored.Revision, Is.EqualTo(1));
            Assert.That(tooFar.Current, Is.Null);
            Assert.That(missing.Current, Is.Null);
        });
    }

    [Test]
    public async Task AScreenReadDuringTheLoad_WaitsForTheRestoredState()
    {
        Presentation talk = NewPresentation(SpeakerA, pages: 5);
        PresentationStore store = NotLoadedStore(readyTimeout: TimeSpan.FromSeconds(30));

        Task<StoreOutcome<ScreenSnapshot>> reading = store.GetScreenAsync(None);
        bool answeredEarly = reading.IsCompleted;
        store.RestoreLibrary([talk], new PresentationScreenRecord(talk.Id, 3, Start));

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(answeredEarly, Is.False, "never \"nothing on screen\" while loading");
            Assert.That((await reading).Result.Value.Current?.PageNumber, Is.EqualTo(3));
        });
    }

    // Feature 018, User Story 3: kept 7 days unused, then gone from storage too; nothing left behind (FR-006, SC-006).

    [Test]
    public async Task UnusedForAWeek_IsRemovedWithItsObjects_ButNotADayEarlier()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.WaitForCleanUpAsync();

        clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromHours(1));
        IReadOnlyList<PresentationDto> almost = (await store.ListAsync(Admin, None)).Result.Value;
        clock.Advance(TimeSpan.FromHours(1));
        StoreOutcome<IReadOnlyList<PresentationDto>> week = await store.ListAsync(Admin, None);
        await store.WaitForCleanUpAsync();

        Assert.Multiple(() =>
        {
            Assert.That(almost.Single().Id, Is.EqualTo(talk.Id), "6 days 23 hours: still there");
            Assert.That(week.Result.Value, Is.Empty);
            Assert.That(week.Notify, Is.True, "open pages hear it went");
            Assert.That(bucket.Keys, Is.Empty, "the manifest and pages are deleted too");
        });
    }

    [Test]
    public async Task OnScreen_IsNeverRemoved_EvenUnusedForEightDays()
    {
        PresentationStore store = NewStore();
        PresentationDto talk = await UploadAsync(store, NewUpload(SpeakerA, 2));
        await store.ShowAsync(talk.Id, 1, CallerA, None);

        clock.Advance(TimeSpan.FromDays(8));
        IReadOnlyList<PresentationDto> listed = (await store.ListAsync(Admin, None)).Result.Value;
        await store.WaitForCleanUpAsync();

        Assert.Multiple(() =>
        {
            Assert.That(listed.Single().Id, Is.EqualTo(talk.Id));
            Assert.That(bucket.Keys, Does.Contain(PresentationKeys.Manifest(talk.Id)));
        });
    }

    [Test]
    public async Task AnUploadIdleForTenMinutes_LeavesNoPagesBehind()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 3));
        await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);
        await AddAsync(store, uploadId, 2, Jpeg(), SpeakerA);

        clock.Advance(TimeSpan.FromMinutes(10));
        await store.ListAsync(Admin, None);
        await store.WaitForCleanUpAsync();

        Assert.That(bucket.Keys, Is.Empty);
    }

    [Test]
    public async Task ARefusedPage_LeavesNoPagesOfItsUploadBehind()
    {
        PresentationStore store = NewStore();
        Guid uploadId = await StartAsync(store, NewUpload(SpeakerA, 3));
        await AddAsync(store, uploadId, 1, Jpeg(), SpeakerA);

        Result<bool> refused = await AddAsync(store, uploadId, 2, "%PDF"u8.ToArray(), SpeakerA);
        await store.WaitForCleanUpAsync();

        Assert.Multiple(() =>
        {
            Assert.That(refused.Error, Is.EqualTo(PresentationErrors.PageNotPicture));
            Assert.That(bucket.Keys, Is.Empty);
        });
    }

    /// <summary>A presentation as a manifest would restore it.</summary>
    private Presentation NewPresentation(Guid owner, int pages)
    {
        PresentationUpload upload = NewUpload(owner, pages);
        for (int number = 1; number <= pages; number++)
        {
            upload.AddPage(number, PictureKind.Jpeg, Jpeg(), new PresentationOptions().ToLimits(), clock.GetUtcNow());
        }

        return upload.Complete(clock.GetUtcNow()).Value;
    }

    /// <summary>Starts an upload and adds every page, without completing it.</summary>
    private static async Task<Guid> StartAndFillAsync(PresentationStore store, PresentationUpload upload)
    {
        Guid uploadId = await StartAsync(store, upload);
        for (int number = 1; number <= upload.PageCount; number++)
        {
            await AddAsync(store, uploadId, number, Jpeg(), upload.UploadedById);
        }

        return uploadId;
    }
}
