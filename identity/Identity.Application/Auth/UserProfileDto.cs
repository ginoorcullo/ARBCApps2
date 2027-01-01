namespace Identity.Application.Auth;

/// <summary>A user's profile as shown to them. Never contains password data.</summary>
/// <param name="Id">The user id.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Roles">
/// Their role in each app, by the app's code, for example <c>conference</c>: <c>Host</c>. An app that isn't in it is an app
/// they have no access to.
/// </param>
public sealed record UserProfileDto(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Username,
    IReadOnlyDictionary<string, string> Roles);
