using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>
/// A user's sign-in secret, kept apart from the profile so listing or reading accounts never touches it.
/// </summary>
public sealed class UserDetails : AuditableEntity
{
    internal UserDetails(Guid userId, string passwordHash)
    {
        UserId = userId;
        Password = passwordHash;
    }

    // For EF Core, which loads rows through this constructor.
    private UserDetails()
    {
        Password = string.Empty;
    }

    /// <summary>The owning user's id; also this record's key.</summary>
    public Guid UserId { get; private set; }

    /// <summary>A password hash, never plain text.</summary>
    public string Password { get; private set; }

    internal void ReplacePassword(string passwordHash) => Password = passwordHash;
}
