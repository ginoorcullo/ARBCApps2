using Conference.Domain.Common;

namespace Conference.Domain.References;

/// <summary>
/// An access level a user can hold (reference data, seeded, fixed ids).
/// </summary>
public sealed class Access : AuditableEntity
{
    /// <summary>The maximum length of <see cref="Description"/>.</summary>
    public const int MaxDescriptionLength = 10;

    // For EF Core, which loads rows through this constructor.
    private Access()
    {
        Description = string.Empty;
    }

    /// <summary>The fixed id.</summary>
    public AccessId Id { get; private set; }

    /// <summary>The display name, unique, at most 10 characters.</summary>
    public string Description { get; private set; }
}
