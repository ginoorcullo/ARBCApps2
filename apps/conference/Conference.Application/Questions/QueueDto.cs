namespace Conference.Application.Questions;

/// <summary>The answering queue as a host sees it before reordering (US6).</summary>
/// <param name="Version">The queue version; sent back when saving a new order, so a stale list is refused.</param>
/// <param name="IsDisplayLive">Whether the display is live (then the first question must stay first).</param>
/// <param name="MaxActive">The queue limit.</param>
/// <param name="Questions">The queued questions, position 1 first.</param>
public sealed record QueueDto(int Version, bool IsDisplayLive, int MaxActive, IReadOnlyList<QuestionDto> Questions);
