using Conference.Domain.Common;

namespace Conference.Domain.References;

/// <summary>
/// A stage a question can be in (reference data, seeded, fixed ids).
/// </summary>
public sealed class QuestionStatus : AuditableEntity
{
    /// <summary>The maximum length of <see cref="Description"/>.</summary>
    public const int MaxDescriptionLength = 10;

    // For EF Core, which loads rows through this constructor.
    private QuestionStatus()
    {
        Description = string.Empty;
    }

    /// <summary>The fixed id.</summary>
    public QuestionStatusId Id { get; private set; }

    /// <summary>The display name, unique, at most 10 characters.</summary>
    public string Description { get; private set; }
}
