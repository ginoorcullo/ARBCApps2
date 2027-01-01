using Shared.Application;

namespace Identity.Application.Abstractions;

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

    /// <summary>The signed-in user's role in one app, as written in the access token.</summary>
    /// <param name="appCode">The app's code, for example <c>hub</c>.</param>
    /// <returns>The role's name, or <see langword="null"/> when nobody is signed in or they have no role there.</returns>
    string? RoleIn(string appCode);
}
