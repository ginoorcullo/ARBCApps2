namespace Conference.Application.Auth;

/// <summary>A user's profile as shown to them. Never contains password data (FR-017).</summary>
/// <param name="Id">The user id.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="AccessLevel">The access level's name: Admin, Host or Guest.</param>
public sealed record UserProfileDto(Guid Id, string FirstName, string LastName, string Email, string Username, string AccessLevel);
