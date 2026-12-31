namespace Shared.Domain;

/// <summary>
/// The names inside the hub's access token. Identity writes them and every app reads them, so changing a value breaks
/// every app. They are in this library because it is the only one that identity's Infrastructure and every Api
/// project both have.
/// </summary>
public static class HubClaims
{
    /// <summary>The account's ID, a GUID. Apps record it as "created by" and "updated by".</summary>
    public const string Subject = "sub";

    /// <summary>The session's ID, a GUID.</summary>
    public const string SessionId = "sid";

    /// <summary>The username.</summary>
    public const string Username = "unique_name";

    /// <summary>The person's first and last name.</summary>
    public const string Name = "name";

    /// <summary>The token's own ID, a GUID that is different for every token.</summary>
    public const string TokenId = "jti";

    /// <summary>Who the token is for: the whole hub. The same value for every app.</summary>
    public const string Audience = "arbc-hub";

    /// <summary>
    /// The claim that holds the person's role in one app, for example <c>role.conference</c>. The token has one per app
    /// they have a role in, and none for the others.
    /// </summary>
    /// <param name="appCode">The app's code, for example <c>conference</c>.</param>
    /// <returns>The claim's name.</returns>
    /// <exception cref="ArgumentException"><paramref name="appCode"/> is blank.</exception>
    public static string RoleFor(string appCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appCode);
        return $"role.{appCode}";
    }
}
