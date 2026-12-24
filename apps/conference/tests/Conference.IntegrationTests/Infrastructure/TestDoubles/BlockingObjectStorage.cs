using Conference.Infrastructure.Presentations.Storage;

namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>
/// Wraps another storage and can hold every put until the test releases it, as a slow or hanging bucket would
/// (feature 018, tasks T019, T020). Counts the puts that reached the inner storage.
/// </summary>
/// <param name="inner">The storage that answers once released.</param>
public sealed class BlockingObjectStorage(IObjectStorage inner) : IObjectStorage
{
    private readonly Lock _gate = new();
    private TaskCompletionSource? _release;
    private readonly List<string> _putKeys = [];
    private readonly SemaphoreSlim _started = new(0);

    /// <summary>The keys put so far, in the order they landed.</summary>
    public IReadOnlyList<string> PutKeys
    {
        get
        {
            lock (_gate)
            {
                return _putKeys.ToList();
            }
        }
    }

    /// <summary>Makes the next puts wait until <see cref="Release"/>.</summary>
    public void Block()
    {
        lock (_gate)
        {
            _release ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    /// <summary>Lets the waiting puts through, and the next ones too.</summary>
    public void Release()
    {
        TaskCompletionSource? release;
        lock (_gate)
        {
            release = _release;
            _release = null;
        }

        release?.TrySetResult();
    }

    /// <summary>Waits until a put has started (blocked or not).</summary>
    /// <returns>A task that completes when one has, or fails after 10 s.</returns>
    public async Task WaitForPutAsync() =>
        Assert.That(await _started.WaitAsync(TimeSpan.FromSeconds(10)), Is.True, "no put started");

    /// <inheritdoc />
    public async Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        Task? wait;
        lock (_gate)
        {
            wait = _release?.Task;
        }

        _started.Release();
        if (wait is not null)
        {
            await wait.WaitAsync(cancellationToken);
        }

        await inner.PutAsync(key, content, contentType, cancellationToken);
        lock (_gate)
        {
            _putKeys.Add(key);
        }
    }

    /// <inheritdoc />
    public Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken) => inner.GetAsync(key, cancellationToken);

    /// <inheritdoc />
    public Task CopyAsync(string sourceKey, string targetKey, CancellationToken cancellationToken) =>
        inner.CopyAsync(sourceKey, targetKey, cancellationToken);

    /// <inheritdoc />
    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken) => inner.DeleteAsync(keys, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<StoredKey>> ListAsync(string prefix, CancellationToken cancellationToken) => inner.ListAsync(prefix, cancellationToken);
}
