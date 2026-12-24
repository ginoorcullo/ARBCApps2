using Conference.Domain.Users;

namespace Conference.Application.Abstractions;

/// <summary>Creates the short-lived access token ("proof of identity", FR-008, FR-009).</summary>
public interface IAccessTokenIssuer
{
    /// <summary>Issues an access token for a user in a session.</summary>
    /// <param name="user">The signed-in user; their id, username and access level go into the token.</param>
    /// <param name="sessionId">The session the token belongs to (<c>sid</c>).</param>
    /// <returns>The signed token and when it expires.</returns>
    AccessToken Issue(User user, Guid sessionId);
}

/// <summary>A signed access token.</summary>
/// <param name="Value">The token to send as <c>Authorization: Bearer</c>.</param>
/// <param name="ExpiresAt">When it stops being accepted.</param>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
