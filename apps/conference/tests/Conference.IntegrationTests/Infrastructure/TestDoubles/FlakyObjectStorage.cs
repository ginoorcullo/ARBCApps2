using Conference.Infrastructure.Presentations.Storage;

namespace Conference.IntegrationTests.Infrastructure.TestDoubles;

/// <summary>An <see cref="IObjectStorage"/> operation, for <see cref="FlakyObjectStorage"/>.</summary>
public enum StorageOperation
{
    /// <summary><see cref="IObjectStorage.PutAsync"/>.</summary>
    Put,

    /// <summary><see cref="IObjectStorage.GetAsync"/>.</summary>
    Get,

    /// <summary><see cref="IObjectStorage.CopyAsync"/> (the target key is checked).</summary>
    Copy,

    /// <summary><see cref="IObjectStorage.DeleteAsync"/> (each key is checked).</summary>
    Delete,

    /// <summary><see cref="IObjectStorage.ListAsync"/> (the prefix is checked).</summary>
    List,
}

/// <summary>One call that reached <see cref="FlakyObjectStorage"/>, failed or not.</summary>
/// <param name="Operation">What was asked.</param>
/// <param name="Key">The key (the target for a copy, the prefix for a list).</param>
public sealed record StorageCall(StorageOperation Operation, string Key);

/// <summary>
/// Wraps another storage and throws <see cref="ObjectStorageException"/> for the operations and keys a test chooses,
/// recording every call in order (feature 018, tasks T010). Stores, loaders and writers are tested against failures
/// with it, and the order of writes ("the manifest last") is read from <see cref="Calls"/>.
/// </summary>
/// <param name="inner">The storage that answers when nothing fails.</param>
public sealed class FlakyObjectStorage(IObjectStorage inner) : IObjectStorage
{
    private readonly Lock _gate = new();
    private readonly List<StorageCall> _calls = [];
    private readonly List<Func<StorageOperation, string, bool>> _failures = [];

    /// <summary>Every call so far, in order. A deletion records one call per key.</summary>
    public IReadOnlyList<StorageCall> Calls
    {
        get
        {
            lock (_gate)
            {
                return _calls.ToList();
            }
        }
    }

    /// <summary>Makes <paramref name="operation"/> fail for keys starting with <paramref name="keyPrefix"/> (all keys when empty).</summary>
    /// <param name="operation">The operation to fail.</param>
    /// <param name="keyPrefix">The keys it fails for.</param>
    public void Fail(StorageOperation operation, string keyPrefix = "") =>
        FailWhen((asked, key) => asked == operation && key.StartsWith(keyPrefix, StringComparison.Ordinal));

    /// <summary>Makes every operation fail, as when the storage can't be reached.</summary>
    public void FailEverything() => FailWhen((_, _) => true);

    /// <summary>Makes calls fail when <paramref name="rule"/> says so.</summary>
    /// <param name="rule">Gets the operation and key; <see langword="true"/> to fail.</param>
    public void FailWhen(Func<StorageOperation, string, bool> rule)
    {
        lock (_gate)
        {
            _failures.Add(rule);
        }
    }

    /// <summary>Stops every failure: the storage works again.</summary>
    public void Heal()
    {
        lock (_gate)
        {
            _failures.Clear();
        }
    }

    /// <summary>Forgets the recorded calls.</summary>
    public void ClearCalls()
    {
        lock (_gate)
        {
            _calls.Clear();
        }
    }

    /// <inheritdoc />
    public Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken)
    {
        Check(StorageOperation.Put, key);
        return inner.PutAsync(key, content, contentType, cancellationToken);
    }

    /// <inheritdoc />
    public Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken)
    {
        Check(StorageOperation.Get, key);
        return inner.GetAsync(key, cancellationToken);
    }

    /// <inheritdoc />
    public Task CopyAsync(string sourceKey, string targetKey, CancellationToken cancellationToken)
    {
        Check(StorageOperation.Copy, targetKey);
        return inner.CopyAsync(sourceKey, targetKey, cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        foreach (string key in keys)
        {
            Check(StorageOperation.Delete, key);
        }

        return inner.DeleteAsync(keys, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<StoredKey>> ListAsync(string prefix, CancellationToken cancellationToken)
    {
        Check(StorageOperation.List, prefix);
        return inner.ListAsync(prefix, cancellationToken);
    }

    private void Check(StorageOperation operation, string key)
    {
        bool fail;
        lock (_gate)
        {
            _calls.Add(new StorageCall(operation, key));
            fail = _failures.Any(rule => rule(operation, key));
        }

        if (fail)
        {
            throw new ObjectStorageException(operation.ToString().ToLowerInvariant(), key);
        }
    }
}
