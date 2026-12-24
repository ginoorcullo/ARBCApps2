using System.Text;
using Amazon.S3;
using Conference.Infrastructure.Presentations;
using Conference.Infrastructure.Presentations.Storage;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Conference.IntegrationTests.Infrastructure.Presentations.Storage;

/// <summary>
/// The R2 client against MinIO, an S3-compatible server in a container (feature 018, research R8). Needs Docker, like
/// the database tests; CI runs it the same way and never touches R2. The real bucket is checked by the quickstart.
/// </summary>
/// <remarks>
/// MinIO's own images left Docker Hub and quay.io in 2025, so this pins Bitnami's frozen copy of a MinIO release.
/// </remarks>
public class R2ObjectStorageTests
{
    private const string Image = "bitnamilegacy/minio:2025.7.23-debian-12-r5";
    private const int S3Port = 9000;
    private const string AccessKey = "askus-test-user";
    private const string SecretKey = "askus-test-secret-8f3k2";
    private const string Bucket = "askus-presentations-test";
    private static readonly CancellationToken None = CancellationToken.None;

    private static IContainer? _container;

    private string prefix = string.Empty;

    private static string ServiceUrl =>
        _container is null
            ? throw new InvalidOperationException("MinIO has not started.")
            : $"http://{_container.Hostname}:{_container.GetMappedPublicPort(S3Port)}";

    [OneTimeSetUp]
    public async Task StartMinioAsync()
    {
        try
        {
            _container = new ContainerBuilder(Image)
                .WithEnvironment("MINIO_ROOT_USER", AccessKey)
                .WithEnvironment("MINIO_ROOT_PASSWORD", SecretKey)
                .WithPortBinding(S3Port, assignRandomHostPort: true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(S3Port).ForPath("/minio/health/live")))
                .Build();
            await _container.StartAsync(None);
        }
        catch (Exception exception)
        {
            Assert.Fail($"Docker Desktop must be running for Conference.IntegrationTests.Infrastructure. ({exception.GetType().Name}: {exception.Message})");
        }

        using AmazonS3Client admin = new(AccessKey, SecretKey, new AmazonS3Config { ServiceURL = ServiceUrl, ForcePathStyle = true });
        await admin.PutBucketAsync(Bucket, None);
    }

    [OneTimeTearDown]
    public async Task StopMinioAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    // Every test works under its own prefix, so they share one bucket without seeing each other's keys.
    [SetUp]
    public void SetUp() => prefix = $"test-{Guid.NewGuid():N}/";

    private static R2ObjectStorage NewStorage(string secret = SecretKey, int pageSize = R2ObjectStorage.MaxKeysPerRequest) =>
        new(
            new PresentationStorageOptions
            {
                AccountId = "unused-with-service-url",
                Bucket = Bucket,
                AccessKeyId = AccessKey,
                SecretAccessKey = secret,
                ServiceUrl = ServiceUrl,
            },
            pageSize);

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    [Test]
    public async Task PutThenGet_ReturnsTheBytesAndTheContentType()
    {
        using R2ObjectStorage storage = NewStorage();
        string key = $"{prefix}pages/1";

        await storage.PutAsync(key, Bytes("page one"), "image/webp", None);
        StoredObject? stored = await storage.GetAsync(key, None);

        Assert.Multiple(() =>
        {
            Assert.That(stored?.Content, Is.EqualTo(Bytes("page one")));
            Assert.That(stored?.ContentType, Is.EqualTo("image/webp"));
        });
    }

    [Test]
    public async Task Get_AMissingKey_IsNull()
    {
        using R2ObjectStorage storage = NewStorage();

        Assert.That(await storage.GetAsync($"{prefix}nothing", None), Is.Null);
    }

    [Test]
    public async Task Copy_KeepsTheBytesAndTheContentType_AndAMissingSourceFails()
    {
        using R2ObjectStorage storage = NewStorage();
        await storage.PutAsync($"{prefix}uploads/1", Bytes("picture"), "image/png", None);

        await storage.CopyAsync($"{prefix}uploads/1", $"{prefix}presentations/1", None);
        StoredObject? copy = await storage.GetAsync($"{prefix}presentations/1", None);
        ObjectStorageException? missing = Assert.ThrowsAsync<ObjectStorageException>(
            () => storage.CopyAsync($"{prefix}uploads/none", $"{prefix}presentations/2", None));

        Assert.Multiple(() =>
        {
            Assert.That(copy?.Content, Is.EqualTo(Bytes("picture")));
            Assert.That(copy?.ContentType, Is.EqualTo("image/png"));
            Assert.That(missing?.Operation, Is.EqualTo("copy"));
        });
    }

    [Test]
    public async Task Delete_RemovesTheKeys_AndMissingOnesAreFine()
    {
        using R2ObjectStorage storage = NewStorage();
        await storage.PutAsync($"{prefix}a", Bytes("a"), "image/jpeg", None);
        await storage.PutAsync($"{prefix}b", Bytes("b"), "image/jpeg", None);

        await storage.DeleteAsync([$"{prefix}a", $"{prefix}missing"], None);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await storage.GetAsync($"{prefix}a", None), Is.Null);
            Assert.That(await storage.GetAsync($"{prefix}b", None), Is.Not.Null);
        });
    }

    [Test]
    public async Task List_ReturnsOnlyThePrefix_SortedAcrossSeveralPages()
    {
        using R2ObjectStorage storage = NewStorage(pageSize: 2);
        string[] keys = [$"{prefix}in/3", $"{prefix}in/1", $"{prefix}in/10", $"{prefix}in/2", $"{prefix}in/4"];
        foreach (string key in keys)
        {
            await storage.PutAsync(key, Bytes(key), "image/jpeg", None);
        }

        await storage.PutAsync($"{prefix}out/1", Bytes("other"), "image/jpeg", None);
        DateTimeOffset before = DateTimeOffset.UtcNow.AddMinutes(-5);

        IReadOnlyList<StoredKey> listed = await storage.ListAsync($"{prefix}in/", None);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(found => found.Key), Is.EqualTo(keys.Order(StringComparer.Ordinal)));
            Assert.That(listed.Select(found => found.LastModified), Has.All.GreaterThan(before), "the time each was written");
        });
    }

    [Test]
    public async Task List_OfAnEmptyPrefix_IsEmpty()
    {
        using R2ObjectStorage storage = NewStorage();

        Assert.That(await storage.ListAsync($"{prefix}nothing/", None), Is.Empty);
    }

    [Test]
    public void AWrongSecret_FailsWithObjectStorageException_WithoutTheSecretInIt()
    {
        const string wrongSecret = "wrong-secret-value-123";
        using R2ObjectStorage storage = NewStorage(secret: wrongSecret);

        ObjectStorageException? refused = Assert.ThrowsAsync<ObjectStorageException>(
            () => storage.PutAsync($"{prefix}a", Bytes("a"), "image/jpeg", None));

        Assert.Multiple(() =>
        {
            Assert.That(refused?.Operation, Is.EqualTo("put"));
            Assert.That(refused?.ToString(), Does.Not.Contain(wrongSecret));
            Assert.That(refused?.ToString(), Does.Not.Contain(SecretKey));
        });
    }
}
