namespace Conference.Api.Http;

/// <summary>What <see cref="RawBody.ReadExactAsync"/> found.</summary>
public abstract record RawBodyResult
{
    private RawBodyResult()
    {
    }

    /// <summary>The body, read in full.</summary>
    /// <param name="Content">Exactly the declared bytes.</param>
    public sealed record Ok(byte[] Content) : RawBodyResult;

    /// <summary>The declared size is above the limit; nothing was read.</summary>
    public sealed record TooLarge : RawBodyResult;

    /// <summary>No usable <c>Content-Length</c> (missing or 0), or a body shorter or longer than declared.</summary>
    public sealed record Invalid : RawBodyResult;
}

/// <summary>
/// Reads a request body straight into memory (feature 016, research R2). Uploaded pages must never touch the disk
/// (FR-010), and <c>IFormFile</c> writes anything over 64 KB to a temporary file, so page uploads come as the raw body
/// instead. The array is allocated once at the declared size: a growing <c>MemoryStream</c> would briefly double it.
/// </summary>
public static class RawBody
{
    /// <summary>Reads exactly <c>Content-Length</c> bytes, refusing anything above <paramref name="maxBytes"/> before reading.</summary>
    /// <param name="request">The request.</param>
    /// <param name="maxBytes">The largest body accepted.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The body, <see cref="RawBodyResult.TooLarge"/> or <see cref="RawBodyResult.Invalid"/>.</returns>
    public static async Task<RawBodyResult> ReadExactAsync(HttpRequest request, long maxBytes, CancellationToken cancellationToken)
    {
        if (request.ContentLength is not long length || length <= 0)
        {
            return new RawBodyResult.Invalid();
        }

        if (length > maxBytes)
        {
            return new RawBodyResult.TooLarge();
        }

        byte[] content = new byte[length];
        int read = 0;
        while (read < content.Length)
        {
            int got = await request.Body.ReadAsync(content.AsMemory(read), cancellationToken);
            if (got == 0)
            {
                return new RawBodyResult.Invalid();
            }

            read += got;
        }

        // A body longer than declared: one more byte means the client lied about its size.
        byte[] probe = new byte[1];
        return await request.Body.ReadAsync(probe, cancellationToken) == 0
            ? new RawBodyResult.Ok(content)
            : new RawBodyResult.Invalid();
    }
}
