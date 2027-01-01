using Identity.Application.Auth;

namespace Identity.Api.Contracts.Auth;

/// <summary>A user's profile. Never contains password data.</summary>
/// <param name="Id">The user id.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Roles">
/// Their role in each app, by the app's code, for example <c>{ "hub": "Admin", "conference": "Host" }</c>. They have no
/// access to an app that isn't in it.
/// </param>
public sealed record UserProfileResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    string Username,
    IReadOnlyDictionary<string, string> Roles)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The response body.</returns>
    public static UserProfileResponse From(UserProfileDto profile) => new(
        profile.Id, profile.FirstName, profile.LastName, profile.Email, profile.Username, profile.Roles);
}
