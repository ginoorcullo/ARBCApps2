using Identity.Domain.Apps;
using Shared.Domain;

namespace Identity.Domain.Accounts;

/// <summary>The role one person has in one app. A person has at most one per app.</summary>
public sealed class UserAppRole : AuditableEntity
{
    internal UserAppRole(Guid userId, AppRole role)
    {
        UserId = userId;
        AppCode = role.AppCode;
        RoleName = role.Name;
    }

    // For EF Core, which loads rows through this constructor.
    private UserAppRole()
    {
        AppCode = string.Empty;
        RoleName = string.Empty;
    }

    /// <summary>The person. Together with <see cref="AppCode"/> it is the key.</summary>
    public Guid UserId { get; private set; }

    /// <summary>The app.</summary>
    public string AppCode { get; private set; }

    /// <summary>The name of the role in that app.</summary>
    public string RoleName { get; private set; }

    internal void ChangeTo(AppRole role) => RoleName = role.Name;
}
