using Conference.Domain.References;
using Shared.Application;

namespace Conference.Application.Abstractions;

/// <summary>
/// Identifies who is performing the current operation.
/// </summary>
public interface ICurrentUser : IAuditUser
{
    /// <summary>Whether a signed-in user is making the request.</summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// The signed-in session's id (the access token's <c>sid</c> claim), or <see langword="null"/> when nobody is
    /// signed in. Every refresh token from one sign-in shares it.
    /// </summary>
    Guid? SessionId { get; }

    /// <summary>
    /// The signed-in person's first and last name from the access token, or <see langword="null"/> when nobody is
    /// signed in.
    /// </summary>
    string? Name { get; }

    /// <summary>
    /// The signed-in user's access level from the access token, or <see langword="null"/> when nobody is signed in or
    /// the level is unknown (feature 015, research R4).
    /// </summary>
    AccessId? AccessLevel { get; }
}
