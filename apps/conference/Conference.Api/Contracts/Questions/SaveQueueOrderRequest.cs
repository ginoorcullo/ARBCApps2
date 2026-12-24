using Conference.Application.Questions.SaveQueueOrder;

namespace Conference.Api.Contracts.Questions;

/// <summary>Body of <c>PUT /api/conference/questions/queue/order</c>.</summary>
/// <param name="Version">The <c>version</c> from the <c>GET /api/conference/questions/queue</c> response the order is based on.</param>
/// <param name="QuestionIds">Every queued question id, in the new order.</param>
/// <remarks>
/// Nullable so a missing field reaches the validator (400 in the contract's format). The values pass through to the
/// command as they are (see <see cref="SaveQueueOrderCommand"/>).
/// </remarks>
public sealed record SaveQueueOrderRequest(int? Version, int[]? QuestionIds)
{
    /// <summary>Turns the request into its command.</summary>
    /// <returns>The command.</returns>
    public SaveQueueOrderCommand ToCommand() => new(Version, QuestionIds);
}
