using Shared.Domain;

namespace Identity.Domain.Apps;

/// <summary>A role that exists in one app. What it allows is decided by the app, not here.</summary>
public sealed class AppRole : AuditableEntity
{
    /// <summary>The role in the app <see cref="App.HubCode"/> that makes someone a hub admin.</summary>
    public const string HubAdmin = "Admin";

    /// <summary>The maximum length of <see cref="Name"/>.</summary>
    public const int MaxNameLength = 30;

    /// <summary>The maximum length of <see cref="DisplayName"/>.</summary>
    public const int MaxDisplayNameLength = 50;

    internal AppRole(string appCode, string name, string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(displayName.Length, MaxDisplayNameLength, nameof(displayName));

        AppCode = appCode;
        Name = name;
        DisplayName = displayName;
    }

    // For EF Core, which loads rows through this constructor.
    private AppRole()
    {
        AppCode = string.Empty;
        Name = string.Empty;
        DisplayName = string.Empty;
    }

    /// <summary>The app this role belongs to. Together with <see cref="Name"/> it is the key.</summary>
    public string AppCode { get; private set; }

    /// <summary>The value written in the access token, for example <c>CoHost</c>.</summary>
    public string Name { get; private set; }

    /// <summary>The name shown to people, for example "Co-Host".</summary>
    public string DisplayName { get; private set; }
}
