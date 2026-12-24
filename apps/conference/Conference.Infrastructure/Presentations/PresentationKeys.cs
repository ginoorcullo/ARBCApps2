using System.Globalization;

namespace Conference.Infrastructure.Presentations;

/// <summary>
/// The bucket's keys (feature 018, contracts/storage-layout.md). Ids are lowercase GUIDs with hyphens, and page numbers
/// have no padding, so <c>presentations/{id}/pages/10</c> sorts before <c>…/2</c>: nothing relies on key order.
/// </summary>
public static class PresentationKeys
{
    /// <summary>Where the manifests are: one per presentation, and its existence is the commit.</summary>
    public const string ManifestsPrefix = "manifests/";

    /// <summary>Where the pages of completed presentations are.</summary>
    public const string PresentationsPrefix = "presentations/";

    /// <summary>Where the pages of uploads in progress are; the bucket's lifecycle rule deletes them after a day.</summary>
    public const string UploadsPrefix = "uploads/";

    /// <summary>What's on screen.</summary>
    public const string Screen = "screen.json";

    private const string ManifestSuffix = ".json";

    /// <summary>The manifest of one presentation.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <returns><c>manifests/{id}.json</c>.</returns>
    public static string Manifest(Guid presentationId) => $"{ManifestsPrefix}{presentationId:D}{ManifestSuffix}";

    /// <summary>One page of a completed presentation.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="pageNumber">The page number, from 1.</param>
    /// <returns><c>presentations/{id}/pages/{n}</c>.</returns>
    public static string Page(Guid presentationId, int pageNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"{PresentationFolder(presentationId)}pages/{pageNumber}");

    /// <summary>Every key of one presentation's pages starts with this.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <returns><c>presentations/{id}/</c>.</returns>
    public static string PresentationFolder(Guid presentationId) => $"{PresentationsPrefix}{presentationId:D}/";

    /// <summary>One page of an upload in progress.</summary>
    /// <param name="uploadId">The upload.</param>
    /// <param name="pageNumber">The page number, from 1.</param>
    /// <returns><c>uploads/{uploadId}/pages/{n}</c>.</returns>
    public static string UploadPage(Guid uploadId, int pageNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"{UploadsPrefix}{uploadId:D}/pages/{pageNumber}");

    /// <summary>The keys of a presentation's pages 1 to <paramref name="pageCount"/>.</summary>
    /// <param name="presentationId">The presentation.</param>
    /// <param name="pageCount">How many pages it has.</param>
    /// <returns>The keys, in page order.</returns>
    public static IReadOnlyList<string> Pages(Guid presentationId, int pageCount) =>
        Enumerable.Range(1, pageCount).Select(number => Page(presentationId, number)).ToList();

    /// <summary>Reads the presentation id from a manifest's key.</summary>
    /// <param name="key">A key under <see cref="ManifestsPrefix"/>.</param>
    /// <param name="presentationId">The id, when the key is a manifest's.</param>
    /// <returns>Whether the key is <c>manifests/{guid}.json</c>.</returns>
    public static bool TryReadManifestId(string key, out Guid presentationId)
    {
        presentationId = Guid.Empty;
        if (!key.StartsWith(ManifestsPrefix, StringComparison.Ordinal) || !key.EndsWith(ManifestSuffix, StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> id = key.AsSpan(ManifestsPrefix.Length, key.Length - ManifestsPrefix.Length - ManifestSuffix.Length);
        return Guid.TryParseExact(id, "D", out presentationId);
    }

    /// <summary>Reads the presentation id from a page's key.</summary>
    /// <param name="key">A key under <see cref="PresentationsPrefix"/>.</param>
    /// <param name="presentationId">The id, when the key is in a presentation's folder.</param>
    /// <returns>Whether the key is <c>presentations/{guid}/…</c>.</returns>
    public static bool TryReadPresentationId(string key, out Guid presentationId)
    {
        presentationId = Guid.Empty;
        if (!key.StartsWith(PresentationsPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> rest = key.AsSpan(PresentationsPrefix.Length);
        int slash = rest.IndexOf('/');
        return slash > 0 && Guid.TryParseExact(rest[..slash], "D", out presentationId);
    }
}
