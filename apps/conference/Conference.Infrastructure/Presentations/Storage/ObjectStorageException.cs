namespace Conference.Infrastructure.Presentations.Storage;

/// <summary>
/// An <see cref="IObjectStorage"/> call failed for a reason other than a missing object: the storage can't be reached,
/// refused the keys, or answered with an error (feature 018). The message names the operation and the key, and never a
/// credential, so it is safe to log.
/// </summary>
public sealed class ObjectStorageException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="operation">What was attempted, for example <c>put</c>.</param>
    /// <param name="key">The key or prefix it was attempted on.</param>
    /// <param name="innerException">What the storage client threw, if anything.</param>
    public ObjectStorageException(string operation, string key, Exception? innerException = null)
        : base($"Object storage {operation} failed for '{key}'.", innerException)
    {
        Operation = operation;
        Key = key;
    }

    /// <summary>What was attempted.</summary>
    public string Operation { get; }

    /// <summary>The key or prefix it was attempted on.</summary>
    public string Key { get; }
}
