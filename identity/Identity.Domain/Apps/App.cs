using Shared.Domain;

namespace Identity.Domain.Apps;

/// <summary>
/// An app of the hub that people can have a role in. Apps and their roles are rows that a migration adds, so a new app
/// needs no change to existing accounts.
/// </summary>
public sealed class App : AuditableEntity
{
    /// <summary>
    /// The code of the hub itself. It is in the list of apps, so being a hub admin is a role like any other, and still
    /// separate from every app's own roles.
    /// </summary>
    public const string HubCode = "hub";

    /// <summary>The maximum length of <see cref="Code"/>.</summary>
    public const int MaxCodeLength = 30;

    /// <summary>The maximum length of <see cref="Name"/>.</summary>
    public const int MaxNameLength = 50;

    private readonly List<AppRole> _roles = [];

    /// <summary>Creates an app without roles.</summary>
    /// <param name="code">Lowercase letters, digits and <c>-</c>, at most 30 characters.</param>
    /// <param name="name">The name shown to people, at most 50 characters.</param>
    /// <exception cref="ArgumentException">
    /// A value breaks its rule. This is a mistake in the code, because people never type in apps.
    /// </exception>
    public App(string code, string name)
    {
        if (!IsValidCode(code))
        {
            throw new ArgumentException(
                $"An app code has 1 to {MaxCodeLength} characters: lowercase letters, digits and '-'.", nameof(code));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));

        Code = code;
        Name = name;
    }

    // For EF Core, which loads rows through this constructor.
    private App()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    /// <summary>The key, for example <c>conference</c>. It is part of the claim name in the access token.</summary>
    public string Code { get; private set; }

    /// <summary>The name shown to people.</summary>
    public string Name { get; private set; }

    /// <summary>
    /// Changes when a hub admin is taken away, so two hub admins who remove each other at the same moment can't both
    /// succeed.
    /// </summary>
    public int Version { get; private set; }

    /// <summary>The roles a person can have in this app.</summary>
    public IReadOnlyList<AppRole> Roles => _roles;

    /// <summary>Adds a role that people can get in this app.</summary>
    /// <param name="name">The value written in the access token, at most 30 characters.</param>
    /// <param name="displayName">The name shown to people, at most 50 characters.</param>
    /// <returns>The new role.</returns>
    /// <exception cref="ArgumentException">A value breaks its rule, or the app already has this role.</exception>
    public AppRole AddRole(string name, string displayName)
    {
        if (FindRole(name) is not null)
        {
            throw new ArgumentException($"The app '{Code}' already has the role '{name}'.", nameof(name));
        }

        AppRole role = new(Code, name, displayName);
        _roles.Add(role);
        return role;
    }

    /// <summary>Finds one of this app's roles by its exact name.</summary>
    /// <param name="name">The role's name, for example <c>Host</c>.</param>
    /// <returns>The role, or <see langword="null"/> when this app doesn't have it.</returns>
    public AppRole? FindRole(string name) =>
        _roles.Find(role => string.Equals(role.Name, name, StringComparison.Ordinal));

    /// <summary>Raises <see cref="Version"/>. The database then refuses a second change that started from the old one.</summary>
    public void RaiseVersion() => Version++;

    private static bool IsValidCode(string? code) =>
        code is { Length: > 0 and <= MaxCodeLength }
        && code.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '-');
}
