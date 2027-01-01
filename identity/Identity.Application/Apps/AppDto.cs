namespace Identity.Application.Apps;

/// <summary>An app of the hub, with the roles people can have in it.</summary>
/// <param name="Code">The app's code, for example <c>conference</c>.</param>
/// <param name="Name">The name shown to people.</param>
/// <param name="Roles">Its roles.</param>
public sealed record AppDto(string Code, string Name, IReadOnlyList<AppRoleDto> Roles);

/// <summary>A role in an app.</summary>
/// <param name="Name">The value to send when giving the role, for example <c>CoHost</c>.</param>
/// <param name="DisplayName">The name shown to people, for example "Co-Host".</param>
public sealed record AppRoleDto(string Name, string DisplayName);
