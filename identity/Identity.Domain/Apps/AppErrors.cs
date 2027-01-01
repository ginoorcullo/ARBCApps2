using Shared.Domain;

namespace Identity.Domain.Apps;

/// <summary>Expected failures when someone asks about an app.</summary>
public static class AppErrors
{
    /// <summary>The caller has no role in the app. Also the answer for an app that doesn't exist.</summary>
    public static readonly Error NoAccess =
        new("Apps.NoAccess", "Only people with a role in this app can see who else is in it.", ErrorType.Forbidden);
}
