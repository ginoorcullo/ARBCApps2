using System.Diagnostics;
using Conference.Application.Abstractions;
using Conference.Domain.Presentations;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conference.IntegrationTests.Infrastructure.Presentations;

/// <summary>
/// Saving the screen state and last-used times behind the requests (feature 018, research R5): coalescing, the 2-second
/// limit on clearing, retries, the flush on stop, and the hour rule. No Docker.
/// </summary>
public class PresentationStateWriterTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly PresentationLimits Limits = new PresentationOptions().ToLimits();
    private static readonly CancellationToken None = CancellationToken.None;

    // Set in SetUp, before every test.
    private FixedTimeProvider clock = null!;
    private InMemoryObjectStorage bucket = null!;
    private BlockingObjectStorage blocking = null!;
    private PresentationStateWriter writer = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new FixedTimeProvider(Start);
        bucket = new InMemoryObjectStorage(clock);
        blocking = new BlockingObjectStorage(bucket);
        writer = NewWriter(blocking);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        blocking.Release();
        await writer.StopAsync(None);
        writer.Dispose();
    }

    private PresentationStateWriter NewWriter(IObjectStorage on) =>
        new(on, clock, NullLogger<PresentationStateWriter>.Instance, TimeSpan.FromMilliseconds(200), [TimeSpan.FromMilliseconds(5)]);

    private static OnScreen Page(Guid presentationId, int page) => new(presentationId, Guid.NewGuid(), "Maria Santos", page, 20);

    private async Task<PresentationScreenRecord?> StoredScreenAsync()
    {
        StoredObject? stored = await bucket.GetAsync(PresentationKeys.Screen, None);
        return stored is null ? null : PresentationScreenRecord.Read(stored.Content);
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition, string what)
    {
        for (int attempt = 0; attempt < 400; attempt++)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail($"Timed out waiting until {what}.");
    }

    private Presentation NewPresentation()
    {
        Guid owner = Guid.NewGuid();
        PresentationUpload upload = PresentationUpload.Start(owner, "Maria Santos", owner, false, "talk.pdf", 1, Limits, clock.GetUtcNow()).Value;
        upload.AddPage(1, PictureKind.Jpeg, [0xFF, 0xD8, 0xFF, 0x00], Limits, clock.GetUtcNow());
        return upload.Complete(clock.GetUtcNow()).Value;
    }

    private int ScreenWrites() => blocking.PutKeys.Count(key => key == PresentationKeys.Screen);

    [Test]
    public async Task ABurstOfPageTurns_MakesAtMostTwoWrites_TheLastBeingTheNewest()
    {
        Guid talk = Guid.NewGuid();
        await writer.StartAsync(None);
        blocking.Block();

        writer.SaveScreenLater(Page(talk, 1));
        await blocking.WaitForPutAsync();
        for (int page = 2; page <= 10; page++)
        {
            writer.SaveScreenLater(Page(talk, page));
        }

        blocking.Release();
        await EventuallyAsync(async () => (await StoredScreenAsync())?.PageNumber == 10, "page 10 is saved");
        await Task.Delay(100);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ScreenWrites(), Is.EqualTo(2), "one in flight, then only the newest");
            Assert.That((await StoredScreenAsync())?.PresentationId, Is.EqualTo(talk));
        });
    }

    [Test]
    public async Task SavingNow_AfterAPendingLaterState_StoresTheNowState_AndTheOlderOneNeverFollows()
    {
        writer.SaveScreenLater(Page(Guid.NewGuid(), 3));

        await writer.SaveScreenNowAsync(null, None);
        PresentationScreenRecord? afterNow = await StoredScreenAsync();
        await writer.StartAsync(None);
        await Task.Delay(100);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(afterNow, Is.Not.Null);
            Assert.That(afterNow?.PresentationId, Is.Null, "nothing on screen");
            Assert.That(afterNow?.SavedAt, Is.EqualTo(Start));
            Assert.That((await StoredScreenAsync())?.PresentationId, Is.Null, "the older state is never written after it");
            Assert.That(ScreenWrites(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task SavingNow_ReturnsAfterTheTimeLimit_WhenStorageHangs_AndTheStateLandsLater()
    {
        blocking.Block();
        Stopwatch waited = Stopwatch.StartNew();

        await writer.SaveScreenNowAsync(null, None);
        waited.Stop();
        PresentationScreenRecord? whileHanging = await StoredScreenAsync();
        blocking.Release();

        await EventuallyAsync(async () => await StoredScreenAsync() is not null, "the cleared screen lands");
        Assert.Multiple(() =>
        {
            Assert.That(waited.Elapsed, Is.LessThan(TimeSpan.FromSeconds(2)), "never holds the request up");
            Assert.That(whileHanging, Is.Null);
        });
    }

    [Test]
    public async Task AFailingStorage_IsRetried_UntilTheStateIsSaved()
    {
        FlakyObjectStorage flaky = new(bucket);
        flaky.FailEverything();
        using PresentationStateWriter onFlaky = NewWriter(flaky);
        await onFlaky.StartAsync(None);

        await onFlaky.SaveScreenNowAsync(Page(Guid.NewGuid(), 4), None);
        await EventuallyAsync(() => Task.FromResult(flaky.Calls.Count(call => call.Operation == StorageOperation.Put) >= 2), "it retried");
        flaky.Heal();

        await EventuallyAsync(async () => (await StoredScreenAsync())?.PageNumber == 4, "page 4 is saved");
        await onFlaky.StopAsync(None);
    }

    [Test]
    public async Task Stopping_WritesWhatIsStillPending()
    {
        Presentation presentation = NewPresentation();
        clock.Advance(TimeSpan.FromHours(2));
        presentation.Touch(clock.GetUtcNow());
        writer.ScheduleManifestSave(presentation);
        writer.SaveScreenLater(Page(presentation.Id, 7));

        await writer.StopAsync(None);
        StoredObject? manifest = await bucket.GetAsync(PresentationKeys.Manifest(presentation.Id), None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That((await StoredScreenAsync())?.PageNumber, Is.EqualTo(7));
            Assert.That(manifest, Is.Not.Null);
            Assert.That(PresentationManifest.Read(manifest?.Content ?? [], Limits).Value.LastUsedAt, Is.EqualTo(clock.GetUtcNow()));
        });
    }

    [Test]
    public async Task TheManifest_IsSavedOnlyWhenItsLastUseMovedMoreThanAnHour_AndNeverAfterForget()
    {
        Presentation presentation = NewPresentation();
        Presentation forgotten = NewPresentation();
        await writer.StartAsync(None);
        int Manifests() => blocking.PutKeys.Count(key => key == PresentationKeys.Manifest(presentation.Id));

        clock.Advance(TimeSpan.FromMinutes(30));
        presentation.Touch(clock.GetUtcNow());
        writer.ScheduleManifestSave(presentation);
        clock.Advance(TimeSpan.FromMinutes(31));
        presentation.Touch(clock.GetUtcNow());
        writer.ScheduleManifestSave(presentation);
        await EventuallyAsync(() => Task.FromResult(Manifests() == 1), "the manifest is saved once");
        clock.Advance(TimeSpan.FromMinutes(30));
        presentation.Touch(clock.GetUtcNow());
        writer.ScheduleManifestSave(presentation);

        await writer.ForgetAsync(forgotten.Id, None);
        forgotten.Touch(clock.GetUtcNow());
        writer.ScheduleManifestSave(forgotten);
        await writer.StopAsync(None);

        Assert.Multiple(() =>
        {
            Assert.That(Manifests(), Is.EqualTo(1), "30 minutes after the save isn't enough");
            Assert.That(bucket.Keys, Does.Not.Contain(PresentationKeys.Manifest(forgotten.Id)));
        });
    }
}
