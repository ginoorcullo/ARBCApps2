namespace Conference.Domain.Presentations;

/// <summary>
/// The limits the Domain checks (feature 016, FR-007b, FR-008a, FR-011). Application fills them from its settings, so a
/// larger server can allow more (research R13).
/// </summary>
/// <param name="MaxPages">Pages per presentation.</param>
/// <param name="MaxBytesPerPage">Bytes per page picture.</param>
/// <param name="MaxBytesPerPresentation">Bytes of pages per presentation.</param>
/// <param name="MaxTotalBytes">Bytes of all presentations and pending uploads together.</param>
/// <param name="IdleRemoval">How long a presentation may sit unused before it's removed.</param>
/// <param name="UploadIdle">How long an upload may wait for its next page before it's dropped.</param>
public sealed record PresentationLimits(
    int MaxPages,
    long MaxBytesPerPage,
    long MaxBytesPerPresentation,
    long MaxTotalBytes,
    TimeSpan IdleRemoval,
    TimeSpan UploadIdle);
