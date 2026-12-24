using System.Text.Json;
using Conference.Domain.Common;
using Conference.Domain.Presentations;

namespace Conference.Infrastructure.Presentations;

/// <summary>One page in a manifest.</summary>
/// <param name="Number">The page number, from 1.</param>
/// <param name="ContentType">The picture's type.</param>
/// <param name="Bytes">The picture's size.</param>
public sealed record ManifestPage(int Number, string ContentType, long Bytes);

/// <summary>
/// A presentation's details as kept in <c>manifests/{id}.json</c> (feature 018, data-model.md "Manifest"). Written once
/// every page is in place, so its existence is the commit (research R7).
/// </summary>
/// <param name="Version">The format; only <see cref="CurrentVersion"/> is read.</param>
/// <param name="Id">The presentation's id.</param>
/// <param name="OwnerId">The Speaker it belongs to.</param>
/// <param name="OwnerName">The Speaker's name at upload time.</param>
/// <param name="UploadedById">Who uploaded it.</param>
/// <param name="UploadedByAdmin">Whether an Admin uploaded it.</param>
/// <param name="FileName">The original file's name.</param>
/// <param name="UploadedAt">When the upload completed.</param>
/// <param name="LastUsedAt">The last use, saved at most hourly (research R5).</param>
/// <param name="Pages">The pages, in order.</param>
public sealed record PresentationManifest(
    int Version,
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    Guid UploadedById,
    bool UploadedByAdmin,
    string FileName,
    DateTimeOffset UploadedAt,
    DateTimeOffset LastUsedAt,
    IReadOnlyList<ManifestPage> Pages)
{
    /// <summary>The format this version writes and reads.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The content type manifests are stored with.</summary>
    public const string ContentType = "application/json";

    // Web defaults: camelCase names, as in data-model.md, and numbers read leniently.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Describes a presentation.</summary>
    /// <param name="presentation">The presentation.</param>
    /// <returns>Its manifest, in the current format.</returns>
    public static PresentationManifest From(Presentation presentation) => new(
        CurrentVersion,
        presentation.Id,
        presentation.OwnerId,
        presentation.OwnerName,
        presentation.UploadedById,
        presentation.UploadedByAdmin,
        presentation.FileName,
        presentation.UploadedAt,
        presentation.LastUsedAt,
        presentation.Pages.Select(page => new ManifestPage(page.Number, page.ContentType, page.Bytes)).ToList());

    /// <summary>Writes the manifest as UTF-8 JSON.</summary>
    /// <returns>The bytes to store.</returns>
    public byte[] ToJson() => JsonSerializer.SerializeToUtf8Bytes(this, Json);

    /// <summary>Reads a stored manifest and rebuilds its presentation, checked like an upload.</summary>
    /// <param name="json">The stored bytes.</param>
    /// <param name="limits">The limits to check.</param>
    /// <returns>
    /// The presentation, or <see cref="PresentationErrors.Corrupt"/> for bytes that aren't a manifest, another
    /// <see cref="Version"/>, or details <see cref="Presentation.Restore"/> refuses.
    /// </returns>
    public static Result<Presentation> Read(ReadOnlySpan<byte> json, PresentationLimits limits)
    {
        PresentationManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<PresentationManifest>(json, Json);
        }
        catch (JsonException)
        {
            return Result.Failure<Presentation>(PresentationErrors.Corrupt);
        }

        return manifest is null
            ? Result.Failure<Presentation>(PresentationErrors.Corrupt)
            : manifest.ToDomain(limits);
    }

    /// <summary>Rebuilds the presentation, checked like an upload.</summary>
    /// <param name="limits">The limits to check.</param>
    /// <returns>The presentation, or <see cref="PresentationErrors.Corrupt"/>.</returns>
    public Result<Presentation> ToDomain(PresentationLimits limits)
    {
        if (Version != CurrentVersion)
        {
            return Result.Failure<Presentation>(PresentationErrors.Corrupt);
        }

        // JSON can leave Pages or a page null despite the annotations; Restore checks the rest.
        if (Pages is null || Pages.Any(page => page is null))
        {
            return Result.Failure<Presentation>(PresentationErrors.Corrupt);
        }

        IReadOnlyList<PresentationPage> pages =
            Pages.Select(page => new PresentationPage(page.Number, page.ContentType, page.Bytes)).ToList();

        return Presentation.Restore(
            Id, OwnerId, OwnerName, UploadedById, UploadedByAdmin, FileName, pages, UploadedAt, LastUsedAt, limits);
    }
}
