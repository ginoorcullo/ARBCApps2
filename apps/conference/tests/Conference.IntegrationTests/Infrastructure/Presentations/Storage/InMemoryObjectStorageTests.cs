using Conference.Infrastructure.Presentations.Storage;
using Conference.IntegrationTests.Infrastructure.TestDoubles;

namespace Conference.IntegrationTests.Infrastructure.Presentations.Storage;

/// <summary>The in-memory bucket used by tests and by Development without R2 (feature 018, research R8). No Docker.</summary>
public class InMemoryObjectStorageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken None = CancellationToken.None;

    private FixedTimeProvider clock = null!;
    private InMemoryObjectStorage storage = null!;

    [SetUp]
    public void SetUp()
    {
        clock = new FixedTimeProvider(Start);
        storage = new InMemoryObjectStorage(clock);
    }

    [Test]
    public async Task Put_ThenGet_GivesTheBytesAndContentType()
    {
        byte[] bytes = [1, 2, 3];

        await storage.PutAsync("a/1", bytes, "image/png", None);
        bytes[0] = 9;  // the caller reusing its buffer must not change what's stored
        StoredObject? read = await storage.GetAsync("a/1", None);

        Assert.Multiple(() =>
        {
            Assert.That(read?.Content, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(read?.ContentType, Is.EqualTo("image/png"));
        });
    }

    [Test]
    public async Task Get_AMissingKey_IsNull() =>
        Assert.That(await storage.GetAsync("nothing", None), Is.Null);

    [Test]
    public async Task Put_TheSameKeyAgain_Replaces()
    {
        await storage.PutAsync("k", new byte[] { 1 }, "image/jpeg", None);
        await storage.PutAsync("k", new byte[] { 2, 2 }, "image/webp", None);

        StoredObject? read = await storage.GetAsync("k", None);

        Assert.Multiple(() =>
        {
            Assert.That(read?.Content, Is.EqualTo(new byte[] { 2, 2 }));
            Assert.That(read?.ContentType, Is.EqualTo("image/webp"));
        });
    }

    [Test]
    public async Task Copy_KeepsTheSourceAndItsContentType()
    {
        await storage.PutAsync("uploads/u/pages/1", new byte[] { 7 }, "image/jpeg", None);

        await storage.CopyAsync("uploads/u/pages/1", "presentations/p/pages/1", None);

        StoredObject? copy = await storage.GetAsync("presentations/p/pages/1", None);
        Assert.Multiple(() =>
        {
            Assert.That(copy?.Content, Is.EqualTo(new byte[] { 7 }));
            Assert.That(copy?.ContentType, Is.EqualTo("image/jpeg"));
            Assert.That(storage.Keys, Is.EqualTo(new[] { "presentations/p/pages/1", "uploads/u/pages/1" }));
        });
    }

    [Test]
    public void Copy_AMissingSource_Throws()
    {
        ObjectStorageException? thrown = Assert.ThrowsAsync<ObjectStorageException>(async () => await storage.CopyAsync("missing", "target", None));

        Assert.That(thrown?.Message, Does.Contain("missing"));
    }

    [Test]
    public async Task Delete_RemovesTheKeys_AndIgnoresMissingOnes()
    {
        await storage.PutAsync("a", new byte[] { 1 }, "image/jpeg", None);
        await storage.PutAsync("b", new byte[] { 1 }, "image/jpeg", None);

        await storage.DeleteAsync(["a", "never-there"], None);

        Assert.That(storage.Keys, Is.EqualTo(new[] { "b" }));
    }

    [Test]
    public async Task List_GivesOnlyThePrefix_SortedByKey_WithWhenWritten()
    {
        await storage.PutAsync("manifests/b.json", new byte[] { 1 }, "application/json", None);
        clock.Advance(TimeSpan.FromMinutes(5));
        await storage.PutAsync("manifests/a.json", new byte[] { 1 }, "application/json", None);
        await storage.PutAsync("screen.json", new byte[] { 1 }, "application/json", None);

        IReadOnlyList<StoredKey> manifests = await storage.ListAsync("manifests/", None);
        IReadOnlyList<StoredKey> everything = await storage.ListAsync("", None);

        Assert.Multiple(() =>
        {
            Assert.That(manifests, Is.EqualTo(new[]
            {
                new StoredKey("manifests/a.json", Start.AddMinutes(5)),
                new StoredKey("manifests/b.json", Start),
            }));
            Assert.That(everything, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Flaky_FailsOnlyWhatItIsTold_AndRecordsEveryCall()
    {
        FlakyObjectStorage flaky = new(storage);
        flaky.Fail(StorageOperation.Put, "manifests/");

        await flaky.PutAsync("presentations/p/pages/1", new byte[] { 1 }, "image/jpeg", None);
        Assert.ThrowsAsync<ObjectStorageException>(async () => await flaky.PutAsync("manifests/p.json", new byte[] { 1 }, "application/json", None));

        flaky.Heal();
        await flaky.PutAsync("manifests/p.json", new byte[] { 1 }, "application/json", None);

        Assert.Multiple(() =>
        {
            Assert.That(flaky.Calls.Select(call => call.Key), Is.EqualTo(new[] { "presentations/p/pages/1", "manifests/p.json", "manifests/p.json" }));
            Assert.That(storage.Keys, Is.EqualTo(new[] { "manifests/p.json", "presentations/p/pages/1" }));
        });
    }
}
