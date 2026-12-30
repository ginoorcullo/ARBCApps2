using Shared.Domain;

namespace Shared.Application;

/// <summary>
/// Tells the audit step who is saving. An app's own description of the current user can extend this with what only that
/// app needs, such as roles.
/// </summary>
public interface IAuditUser
{
    /// <summary>The signed-in user's ID, or <see cref="SystemIdentity.Id"/> when nobody is signed in.</summary>
    Guid UserId { get; }
}
