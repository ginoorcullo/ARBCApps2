using Conference.Domain.Presentations;

namespace Conference.Application.Abstractions;

/// <summary>
/// Limits for presentations, bound from the <c>Presentations</c> configuration section (feature 016, research R13).
/// Every limit is a setting, so a larger server at go-live can allow more.
/// </summary>
public sealed class PresentationOptions
{
    /// <summary>The configuration section name.</summary>
    public const string SectionName = "Presentations";

    /// <summary>Pages per presentation (<c>Presentations:MaxPages</c>, FR-007b). Defaults to 200.</summary>
    public int MaxPages { get; init; } = 200;

    /// <summary>Bytes per page picture (<c>Presentations:MaxBytesPerPage</c>). Defaults to 4 MB.</summary>
    public long MaxBytesPerPage { get; init; } = 4_194_304;

    /// <summary>Bytes of pages per presentation (<c>Presentations:MaxBytesPerPresentation</c>, FR-007b). Defaults to 40 MB.</summary>
    public long MaxBytesPerPresentation { get; init; } = 41_943_040;

    /// <summary>
    /// Bytes of all presentations and pending uploads together, in storage (<c>Presentations:MaxTotalBytes</c>, 016
    /// FR-008a, 018 FR-004). Defaults to 1 GB, well inside R2's free 10 GB; the startup check refuses more than 10 GB.
    /// </summary>
    public long MaxTotalBytes { get; init; } = 1_073_741_824;

    /// <summary>
    /// Hours a presentation may sit unused before it's removed from the list and from storage
    /// (<c>Presentations:IdleRemovalHours</c>, 018 FR-006). Defaults to 168 (7 days), so a talk uploaded in advance is
    /// still there on the day.
    /// </summary>
    public int IdleRemovalHours { get; init; } = 168;

    /// <summary>Minutes an upload may wait for its next page before it's dropped (<c>Presentations:UploadIdleMinutes</c>). Defaults to 10.</summary>
    public int UploadIdleMinutes { get; init; } = 10;

    /// <summary>The same values as the Domain's limits.</summary>
    /// <returns>The limits.</returns>
    public PresentationLimits ToLimits() => new(
        MaxPages,
        MaxBytesPerPage,
        MaxBytesPerPresentation,
        MaxTotalBytes,
        TimeSpan.FromHours(IdleRemovalHours),
        TimeSpan.FromMinutes(UploadIdleMinutes));
}
