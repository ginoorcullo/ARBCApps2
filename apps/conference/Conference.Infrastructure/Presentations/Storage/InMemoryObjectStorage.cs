namespace Conference.Infrastructure.Presentations.Storage;

/// <summary>
/// Keeps objects in this process's memory (feature 018, research R8): for tests, and for Development without R2
/// settings, where presentations then behave as in feature 016 and are lost on restart. Never used outside
/// Development; the startup check requires R2 there.
/// </summary>
/// <param name="timeProvider">Gives <see cref="StoredKey.LastModified"/>.</param>
public sealed class InMemoryObjectStorage(TimeProvider timeProvider) : IObjectStorage
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _objects = new(StringComparer.Ordinal);

    /// <summary>Every key held right now, sorted. For tests that check what's left in storage.</summary>
    public IReadOnlyList<string> Keys
    {
        get
        {
            lock (_gate)
            {
                return _objects.Keys.Order(StringComparer.Ordinal).ToList();
            }
        }
    }

    /// <inheritdoc />
    public Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Copied, because the caller's buffer may be reused after the call.
        Entry entry = new(content.ToArray(), contentType, timeProvider.GetUtcNow());
        lock (_gate)
        {
            _objects[key] = entry;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_objects.TryGetValue(key, out Entry? entry) ? new StoredObject(entry.Content, entry.ContentType) : null);
        }
    }

    /// <inheritdoc />
    public Task CopyAsync(string sourceKey, string targetKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!_objects.TryGetValue(sourceKey, out Entry? source))
            {
                throw new ObjectStorageException("copy", sourceKey);
            }

            // The bytes are never changed after a put, so the copy can share them.
            _objects[targetKey] = source with { LastModified = timeProvider.GetUtcNow() };
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            foreach (string key in keys)
            {
                _objects.Remove(key);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<StoredKey>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            IReadOnlyList<StoredKey> found = _objects
                .Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new StoredKey(pair.Key, pair.Value.LastModified))
                .ToList();
            return Task.FromResult(found);
        }
    }

    private sealed record Entry(byte[] Content, string ContentType, DateTimeOffset LastModified);
}
