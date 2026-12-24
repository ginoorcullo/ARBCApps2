namespace Conference.Domain.Common;

/// <summary>
/// Base class for every stored entity. Records who created and last changed it, and when.
/// Persistence sets these values (in UTC); domain code never does.
/// </summary>
public abstract class AuditableEntity
{
    /// <summary>The user id that created the record, or <see cref="SystemIdentity.Id"/>.</summary>
    public Guid CreatedBy { get; private set; }

    /// <summary>When the record was created, in UTC.</summary>
    public DateTime CreatedDate { get; private set; }

    /// <summary>The user id that last changed the record, or <see cref="SystemIdentity.Id"/>.</summary>
    public Guid UpdatedBy { get; private set; }

    /// <summary>When the record was last changed, in UTC.</summary>
    public DateTime UpdatedDate { get; private set; }
}
