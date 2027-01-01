using Identity.Domain.Apps;

namespace Identity.UnitTests;

/// <summary>The two apps of the hub, with the roles they start with.</summary>
internal static class TestApps
{
    /// <summary>The hub itself.</summary>
    /// <returns>The app <c>hub</c> with its one role.</returns>
    public static App Hub()
    {
        App app = new(App.HubCode, "ARBC Apps Hub");
        app.AddRole(AppRole.HubAdmin, "Admin");
        return app;
    }

    /// <summary>Conference Ask Us.</summary>
    /// <returns>The app <c>conference</c> with its four roles.</returns>
    public static App Conference()
    {
        App app = new("conference", "Conference Ask Us");
        app.AddRole("Admin", "Admin");
        app.AddRole("Host", "Host");
        app.AddRole("CoHost", "Co-Host");
        app.AddRole("Speaker", "Speaker");
        return app;
    }
}
