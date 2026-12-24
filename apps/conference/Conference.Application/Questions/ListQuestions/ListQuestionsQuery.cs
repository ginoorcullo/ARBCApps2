using Conference.Domain.Common;
using Conference.Domain.References;
using MediatR;

namespace Conference.Application.Questions.ListQuestions;

/// <summary>A host lists questions, optionally of one status (FR-005 to FR-007).</summary>
/// <param name="Status">A status name, ignoring case, or <see langword="null"/> for every status except Rejected.</param>
public sealed record ListQuestionsQuery(string? Status) : IRequest<Result<IReadOnlyList<QuestionDto>>>
{
    /// <summary>
    /// Reads a status name. Only the names count: <see cref="Enum.TryParse{TEnum}(string, bool, out TEnum)"/> would
    /// also accept "3" or "99" (research R10).
    /// </summary>
    /// <param name="status">The requested status.</param>
    /// <returns>The status, or <see langword="null"/> when the text isn't a status name.</returns>
    internal static QuestionStatusId? ParseStatus(string? status) =>
        Enum.GetValues<QuestionStatusId>()
            .Cast<QuestionStatusId?>()
            .FirstOrDefault(id => string.Equals(id.ToString(), status, StringComparison.OrdinalIgnoreCase));
}
