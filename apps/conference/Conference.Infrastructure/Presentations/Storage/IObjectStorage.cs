namespace Conference.Infrastructure.Presentations.Storage;

/// <summary>A stored object's bytes and content type.</summary>
/// <param name="Content">The bytes. Callers never change the array.</param>
/// <param name="ContentType">The content type it was stored with.</param>
public sealed record StoredObject(byte[] Content, string ContentType);

/// <summary>One key found by <see cref="IObjectStorage.ListAsync"/>.</summary>
/// <param name="Key">The object's key.</param>
/// <param name="LastModified">When it was last written.</param>
public sealed record StoredKey(string Key, DateTimeOffset LastModified);

/// <summary>
/// The bucket presentations are kept in (feature 018, research R3): Cloudflare R2 in production, memory in tests and in
/// Development without R2 settings. Keys are laid out in <c>PresentationKeys</c> (contracts/storage-layout.md).
/// </summary>
/// <remarks>
/// Any failure other than a missing object throws <see cref="ObjectStorageException"/>, whose message names the
/// operation and key and never a credential. Callers decide whether a failure refuses the request or is only logged.
/// </remarks>
public interface IObjectStorage
{
    /// <summary>Writes an object, replacing one with the same key.</summary>
    /// <param name="key">The object's key.</param>
    /// <param name="content">The bytes.</param>
    /// <param name="contentType">The content type to store with it.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the object is stored.</returns>
    /// <exception cref="ObjectStorageException">The write failed.</exception>
    Task PutAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken);

    /// <summary>Reads an object.</summary>
    /// <param name="key">The object's key.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The object, or <see langword="null"/> when there is none with that key.</returns>
    /// <exception cref="ObjectStorageException">The read failed for another reason.</exception>
    Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken);

    /// <summary>Copies an object inside the bucket, keeping its content type, without the bytes passing through the API.</summary>
    /// <param name="sourceKey">The object to copy.</param>
    /// <param name="targetKey">The key of the copy; replaced if it exists.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    /// <returns>A task that completes once the copy is stored.</returns>
    /// <exception cref="ObjectStorageException">The copy failed, including when the source is missing.</exception>
    Task CopyAsync(string sourceKey, string targetKey, CancellationToken cancellationToken);

    /// <summary>Deletes objects. Keys that don't exist are fine.</summary>
    /// <param name="keys">The keys to delete.</param>
    /// <param name="cancellationToken">Cancels the deletion.</param>
    /// <returns>A task that completes once every key is gone.</returns>
    /// <exception cref="ObjectStorageException">The deletion failed.</exception>
    Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    /// <summary>Lists the keys that start with <paramref name="prefix"/>.</summary>
    /// <param name="prefix">The start every key must have; empty for all.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    /// <returns>Every matching key, sorted by key.</returns>
    /// <exception cref="ObjectStorageException">The listing failed.</exception>
    Task<IReadOnlyList<StoredKey>> ListAsync(string prefix, CancellationToken cancellationToken);
}
