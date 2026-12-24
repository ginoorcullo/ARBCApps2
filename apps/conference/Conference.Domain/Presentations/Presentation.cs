using Conference.Domain.Common;

namespace Conference.Domain.Presentations;

/// <summary>
/// What one Speaker presents (feature 016, data-model.md). Built by <see cref="PresentationUpload.Complete"/>, or rebuilt
/// from storage by <see cref="Restore"/> after a restart (feature 018), and never changed afterwards except for
/// <see cref="LastUsedAt"/>.
/// </summary>
public sealed class Presentation
{
    private static readonly HashSet<string> PictureTypes = [PictureKind.Jpeg, PictureKind.Png, PictureKind.WebP];

    private Presentation(
        Guid id,
        Guid ownerId,
        string ownerName,
        Guid uploadedById,
        bool uploadedByAdmin,
        string fileName,
        IReadOnlyList<PresentationPage> pages,
        DateTimeOffset uploadedAt,
        DateTimeOffset lastUsedAt)
    {
        Id = id;
        OwnerId = ownerId;
        OwnerName = ownerName;
        UploadedById = uploadedById;
        UploadedByAdmin = uploadedByAdmin;
        FileName = fileName;
        Pages = pages;
        TotalBytes = pages.Sum(page => page.Bytes);
        UploadedAt = uploadedAt;
        LastUsedAt = lastUsedAt;
    }

    /// <summary>New for every completed upload, so it also acts as the version: a new id means new pages.</summary>
    public Guid Id { get; }

    /// <summary>The Speaker account it belongs to. One presentation per owner (FR-008).</summary>
    public Guid OwnerId { get; }

    /// <summary>The owner's first and last name at upload time, for "On screen: page N of M, name" (research R5).</summary>
    public string OwnerName { get; }

    /// <summary>Who uploaded it: the Speaker, or an Admin on their behalf.</summary>
    public Guid UploadedById { get; }

    /// <summary>Whether an Admin uploaded it for the Speaker (FR-008c).</summary>
    public bool UploadedByAdmin { get; }

    /// <summary>The original file's name, trimmed. Shown only.</summary>
    public string FileName { get; }

    /// <summary>The pages, numbered 1 to N with no gaps.</summary>
    public IReadOnlyList<PresentationPage> Pages { get; }

    /// <summary>The sum of the pages' sizes.</summary>
    public long TotalBytes { get; }

    /// <summary>When the upload completed.</summary>
    public DateTimeOffset UploadedAt { get; }

    /// <summary>The last upload, show or page turn. The idle clean-up counts from it (018 FR-006).</summary>
    public DateTimeOffset LastUsedAt { get; private set; }

    /// <summary>Records a use (a show or a page turn).</summary>
    /// <param name="now">The current time.</param>
    public void Touch(DateTimeOffset now) => LastUsedAt = now;

    /// <summary>Whether it has gone unused for at least <paramref name="idle"/>.</summary>
    /// <param name="now">The current time.</param>
    /// <param name="idle">The allowed idle time.</param>
    /// <returns><see langword="true"/> when <c>now - LastUsedAt &gt;= idle</c>.</returns>
    public bool IsIdle(DateTimeOffset now, TimeSpan idle) => now - LastUsedAt >= idle;

    /// <summary>Builds a new presentation from a complete upload, with a new id.</summary>
    internal static Presentation FromUpload(PresentationUpload upload, IReadOnlyList<PresentationPage> pages, DateTimeOffset completedAt) =>
        new(
            Guid.NewGuid(),
            upload.OwnerId,
            upload.OwnerName,
            upload.UploadedById,
            upload.UploadedByAdmin,
            upload.FileName,
            pages,
            completedAt,
            completedAt);

    /// <summary>
    /// Rebuilds a presentation from what storage kept (feature 018, data-model.md "Manifest"), checking it as an upload
    /// would have been checked, because a stored file can be damaged or from a version with other limits.
    /// </summary>
    /// <param name="id">The presentation's id, kept across restarts.</param>
    /// <param name="ownerId">The Speaker it belongs to.</param>
    /// <param name="ownerName">The Speaker's name at upload time.</param>
    /// <param name="uploadedById">Who uploaded it.</param>
    /// <param name="uploadedByAdmin">Whether an Admin uploaded it.</param>
    /// <param name="fileName">The original file's name.</param>
    /// <param name="pages">The pages' details, in any order.</param>
    /// <param name="uploadedAt">When the upload completed.</param>
    /// <param name="lastUsedAt">The last use that was saved.</param>
    /// <param name="limits">The limits to check.</param>
    /// <returns>
    /// The presentation with its pages in order, or <see cref="PresentationErrors.Corrupt"/> for an empty page list,
    /// gaps or duplicate numbers, more than <c>MaxPages</c>, a page of 0 bytes or over <c>MaxBytesPerPage</c>, a total
    /// over <c>MaxBytesPerPresentation</c>, or a content type other than JPEG, PNG or WebP.
    /// </returns>
    public static Result<Presentation> Restore(
        Guid id,
        Guid ownerId,
        string ownerName,
        Guid uploadedById,
        bool uploadedByAdmin,
        string fileName,
        IReadOnlyList<PresentationPage> pages,
        DateTimeOffset uploadedAt,
        DateTimeOffset lastUsedAt,
        PresentationLimits limits)
    {
        // A manifest read from JSON can hold nulls despite the annotations, so they're checked like everything else.
        if (id == Guid.Empty || ownerId == Guid.Empty || ownerName is null || fileName is null || pages is null)
        {
            return Result.Failure<Presentation>(PresentationErrors.Corrupt);
        }

        if (pages.Count == 0 || pages.Count > limits.MaxPages)
        {
            return Result.Failure<Presentation>(PresentationErrors.Corrupt);
        }

        List<PresentationPage> ordered = pages.OrderBy(page => page?.Number ?? 0).ToList();
        long total = 0;
        for (int index = 0; index < ordered.Count; index++)
        {
            PresentationPage? page = ordered[index];
            if (page is null
                || page.Number != index + 1
                || page.Bytes < 1
                || page.Bytes > limits.MaxBytesPerPage
                || page.ContentType is null
                || !PictureTypes.Contains(page.ContentType))
            {
                return Result.Failure<Presentation>(PresentationErrors.Corrupt);
            }

            total += page.Bytes;
        }

        if (total > limits.MaxBytesPerPresentation)
        {
            return Result.Failure<Presentation>(PresentationErrors.Corrupt);
        }

        return Result.Success(new Presentation(
            id, ownerId, ownerName, uploadedById, uploadedByAdmin, fileName, ordered, uploadedAt, lastUsedAt));
    }
}
