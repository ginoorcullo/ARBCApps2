using Identity.Application.Apps;

namespace Identity.Api.Contracts.Apps;

/// <summary>An app of the hub, with the roles people can have in it.</summary>
/// <param name="Code">The app's code, used in addresses and in the <c>roles</c> of an account.</param>
/// <param name="Name">The name shown to people.</param>
/// <param name="Roles">Its roles.</param>
public sealed record AppResponse(string Code, string Name, IReadOnlyList<AppRoleResponse> Roles)
{
    /// <summary>Maps the handler's result.</summary>
    /// <param name="app">The app.</param>
    /// <returns>The response body.</returns>
    public static AppResponse From(AppDto app) =>
        new(app.Code, app.Name, app.Roles.Select(role => new AppRoleResponse(role.Name, role.DisplayName)).ToList());
}

/// <summary>A role in an app.</summary>
/// <param name="Name">The value to send when giving the role, for example "CoHost".</param>
/// <param name="DisplayName">The name shown to people, for example "Co-Host".</param>
public sealed record AppRoleResponse(string Name, string DisplayName);
