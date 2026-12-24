using Conference.Domain.Presentations;

namespace Conference.Application.Presentations;

/// <summary>A stored presentation, without its pages (feature 016, FR-008b).</summary>
/// <param name="Id">The presentation's id (new per upload).</param>
/// <param name="OwnerId">The Speaker it belongs to.</param>
/// <param name="OwnerName">The Speaker's first and last name.</param>
/// <param name="FileName">The original file's name.</param>
/// <param name="PageCount">How many pages it has.</param>
/// <param name="TotalBytes">The pages' total size.</param>
/// <param name="UploadedAt">When the upload completed.</param>
/// <param name="UploadedByAdmin">Whether an Admin uploaded it for the Speaker (FR-008c).</param>
public sealed record PresentationDto(
    Guid Id,
    Guid OwnerId,
    string OwnerName,
    string FileName,
    int PageCount,
    long TotalBytes,
    DateTimeOffset UploadedAt,
    bool UploadedByAdmin)
{
    /// <summary>Reads a presentation.</summary>
    /// <param name="presentation">The presentation.</param>
    /// <returns>The DTO.</returns>
    public static PresentationDto From(Presentation presentation) => new(
        presentation.Id,
        presentation.OwnerId,
        presentation.OwnerName,
        presentation.FileName,
        presentation.Pages.Count,
        presentation.TotalBytes,
        presentation.UploadedAt,
        presentation.UploadedByAdmin);
}
