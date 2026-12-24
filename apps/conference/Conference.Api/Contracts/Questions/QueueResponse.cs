using Conference.Application.Questions;

namespace Conference.Api.Contracts.Questions;

/// <summary>The answering queue (contracts/questions-api.md).</summary>
/// <param name="Version">Send this back in <see cref="SaveQueueOrderRequest"/>.</param>
/// <param name="IsDisplayLive">Whether the display is live (then the first question must stay first).</param>
/// <param name="MaxActive">The queue limit.</param>
/// <param name="Questions">The queued questions, position 1 first.</param>
public sealed record QueueResponse(int Version, bool IsDisplayLive, int MaxActive, IReadOnlyList<QuestionResponse> Questions)
{
    /// <summary>Maps the Application DTO to the response.</summary>
    /// <param name="dto">The DTO.</param>
    /// <returns>The response.</returns>
    public static QueueResponse From(QueueDto dto) =>
        new(dto.Version, dto.IsDisplayLive, dto.MaxActive, dto.Questions.Select(QuestionResponse.From).ToList());
}
