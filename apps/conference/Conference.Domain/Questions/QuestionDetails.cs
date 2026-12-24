namespace Conference.Domain.Questions;

/// <summary>
/// Optional details about a question, stored together in one holder (<c>OtherDetails</c>, feature 013). A new detail
/// is a new property here; no migration (research R1).
/// </summary>
/// <param name="Church">
/// The guest's church, trimmed, or <see langword="null"/> when none was given. At most 60 characters. Seen only by
/// Hosts and Admins (spec FR-011).
/// </param>
public sealed record QuestionDetails(string? Church)
{
    /// <summary>The maximum length of the church, after trimming.</summary>
    public const int MaxChurchLength = 60;

    /// <summary>No details: what every question sent before feature 013 reads as.</summary>
    public static QuestionDetails None { get; } = new((string?)null);
}
