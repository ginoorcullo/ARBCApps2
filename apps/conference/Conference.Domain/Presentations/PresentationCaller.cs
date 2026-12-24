using Conference.Domain.References;

namespace Conference.Domain.Presentations;

/// <summary>Who is asking, for the presentation rules (feature 016). Built by handlers from the signed-in user.</summary>
/// <param name="UserId">The signed-in user's id.</param>
/// <param name="Level">Their access level, or <see langword="null"/> when unknown.</param>
public sealed record PresentationCaller(Guid UserId, AccessId? Level)
{
    /// <summary>Whether the caller is an Admin, who may act on any presentation (FR-004).</summary>
    public bool IsAdmin => Level == AccessId.Admin;

    /// <summary>Whether the caller is a Speaker.</summary>
    public bool IsSpeaker => Level == AccessId.Speaker;
}
