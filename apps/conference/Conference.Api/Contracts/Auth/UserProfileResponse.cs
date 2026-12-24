using Conference.Application.Auth;

namespace Conference.Api.Contracts.Auth;

/// <summary>A user's profile. Never contains password data (FR-017).</summary>
/// <param name="Id">The user id.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="AccessLevel">Admin, Host or Guest.</param>
public sealed record UserProfileResponse(Guid Id, string FirstName, string LastName, string Email, string Username, string AccessLevel)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The response body.</returns>
    public static UserProfileResponse From(UserProfileDto profile) => new(
        profile.Id, profile.FirstName, profile.LastName, profile.Email, profile.Username, profile.AccessLevel);
}
