using Conference.Domain.Common;

namespace Conference.Domain.Presentations;

/// <summary>
/// An upload in progress (feature 016, research R2): pages arrive one by one while the device keeps preparing, and the
/// presentation exists only once every page is in (FR-008, FR-023).
/// </summary>
public sealed class PresentationUpload
{
    private readonly Dictionary<int, PresentationPage> _received = [];

    private PresentationUpload(
        Guid ownerId,
        string ownerName,
        Guid uploadedById,
        bool uploadedByAdmin,
        string fileName,
        int pageCount,
        DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        OwnerId = ownerId;
        OwnerName = ownerName;
        UploadedById = uploadedById;
        UploadedByAdmin = uploadedByAdmin;
        FileName = fileName;
        PageCount = pageCount;
        LastActivityAt = now;
    }

    /// <summary>The <c>uploadId</c>.</summary>
    public Guid Id { get; }

    /// <summary>The Speaker the presentation will belong to.</summary>
    public Guid OwnerId { get; }

    /// <summary>The owner's first and last name.</summary>
    public string OwnerName { get; }

    /// <summary>Who is uploading: the Speaker, or an Admin on their behalf. Only they may continue the upload.</summary>
    public Guid UploadedById { get; }

    /// <summary>Whether an Admin is uploading for the Speaker.</summary>
    public bool UploadedByAdmin { get; }

    /// <summary>The original file's name, trimmed.</summary>
    public string FileName { get; }

    /// <summary>How many pages were announced at the start.</summary>
    public int PageCount { get; }

    /// <summary>The pages received so far, by number: their details only, never the bytes.</summary>
    public IReadOnlyDictionary<int, PresentationPage> Received => _received;

    /// <summary>The bytes received so far.</summary>
    public long ReceivedBytes { get; private set; }

    /// <summary>The start, or the last page. The upload is dropped after a quiet spell (research R3).</summary>
    public DateTimeOffset LastActivityAt { get; private set; }

    /// <summary>Starts an upload.</summary>
    /// <param name="ownerId">The Speaker the presentation will belong to.</param>
    /// <param name="ownerName">The owner's first and last name.</param>
    /// <param name="uploadedById">Who is uploading.</param>
    /// <param name="uploadedByAdmin">Whether an Admin is uploading for the Speaker.</param>
    /// <param name="fileName">The original file's name; trimmed here.</param>
    /// <param name="pageCount">How many pages will follow.</param>
    /// <param name="limits">The limits to check.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The upload, or <see cref="PresentationErrors.TooManyPages"/> unless 1 to <c>MaxPages</c> pages.</returns>
    public static Result<PresentationUpload> Start(
        Guid ownerId,
        string ownerName,
        Guid uploadedById,
        bool uploadedByAdmin,
        string fileName,
        int pageCount,
        PresentationLimits limits,
        DateTimeOffset now)
    {
        if (pageCount < 1 || pageCount > limits.MaxPages)
        {
            return Result.Failure<PresentationUpload>(PresentationErrors.TooManyPages);
        }

        return Result.Success(new PresentationUpload(ownerId, ownerName, uploadedById, uploadedByAdmin, fileName.Trim(), pageCount, now));
    }

    /// <summary>
    /// Adds one page. Sending the same number again replaces that page, so a retry after a dropped connection is
    /// harmless.
    /// </summary>
    /// <param name="number">The page number.</param>
    /// <param name="contentType">The declared content type.</param>
    /// <param name="content">The picture's bytes.</param>
    /// <param name="limits">The limits to check.</param>
    /// <param name="now">The current time.</param>
    /// <returns>
    /// Success, or in this order: <see cref="PresentationErrors.PageOutOfRange"/>,
    /// <see cref="PresentationErrors.PageTooLarge"/>, <see cref="PresentationErrors.PageNotPicture"/>,
    /// <see cref="PresentationErrors.TooLarge"/>.
    /// </returns>
    public Result AddPage(int number, string? contentType, byte[] content, PresentationLimits limits, DateTimeOffset now)
    {
        if (number < 1 || number > PageCount)
        {
            return Result.Failure(PresentationErrors.PageOutOfRange);
        }

        if (content.LongLength > limits.MaxBytesPerPage)
        {
            return Result.Failure(PresentationErrors.PageTooLarge);
        }

        if (!PictureKind.Matches(contentType, content))
        {
            return Result.Failure(PresentationErrors.PageNotPicture);
        }

        long total = ReceivedBytes + GrowthIfAdded(number, content);
        if (total > limits.MaxBytesPerPresentation)
        {
            return Result.Failure(PresentationErrors.TooLarge);
        }

        // Detect already succeeded inside Matches, so the stored type is the real one, without parameters.
        _received[number] = new PresentationPage(number, PictureKind.Detect(content)!, content.LongLength);
        ReceivedBytes = total;
        LastActivityAt = now;
        return Result.Success();
    }

    /// <summary>How many bytes adding this page would add, after replacing a page with the same number.</summary>
    /// <param name="number">The page number.</param>
    /// <param name="content">The picture's bytes.</param>
    /// <returns>The change in <see cref="ReceivedBytes"/>; negative when a larger page is replaced by a smaller one.</returns>
    public long GrowthIfAdded(int number, byte[] content) =>
        content.LongLength - (_received.TryGetValue(number, out PresentationPage? earlier) ? earlier.Bytes : 0);

    /// <summary>Whether no page has arrived for at least <paramref name="idle"/>.</summary>
    /// <param name="now">The current time.</param>
    /// <param name="idle">The allowed quiet time.</param>
    /// <returns><see langword="true"/> when the upload should be dropped.</returns>
    public bool IsIdle(DateTimeOffset now, TimeSpan idle) => now - LastActivityAt >= idle;

    /// <summary>Turns the upload into a presentation, once every page is in.</summary>
    /// <param name="now">The current time.</param>
    /// <returns>The presentation, or <see cref="PresentationErrors.UploadIncomplete"/> while any page is missing.</returns>
    public Result<Presentation> Complete(DateTimeOffset now)
    {
        List<PresentationPage> pages = new(PageCount);
        for (int number = 1; number <= PageCount; number++)
        {
            if (!_received.TryGetValue(number, out PresentationPage? page))
            {
                return Result.Failure<Presentation>(PresentationErrors.UploadIncomplete);
            }

            pages.Add(page);
        }

        return Result.Success(Presentation.FromUpload(this, pages, now));
    }
}
