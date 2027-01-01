using Identity.Domain.Apps;

namespace Identity.Infrastructure.Persistence;

/// <summary>The rows that the migrations add: the apps of the hub and their roles.</summary>
/// <remarks>
/// A new app is added here, followed by a new migration. Real <see cref="App"/> objects are used, so a code that breaks the
/// rules fails when the model is built, and never reaches a database.
/// </remarks>
internal static class SeedData
{
    // Must stay constant: a changing value like DateTime.UtcNow would make EF see a model change, and generate a new
    // re-seeding migration, every time.
    public static readonly DateTime SeedDate = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Every app with its roles.</summary>
    public static readonly IReadOnlyList<App> Apps = [Hub(), Conference()];

    private static App Hub()
    {
        App app = new(App.HubCode, "ARBC Apps Hub");
        app.AddRole(AppRole.HubAdmin, "Admin");
        return app;
    }

    // The role names are the ones Conference's code compares with. Only the display names may be changed freely.
    private static App Conference()
    {
        App app = new("conference", "Conference Ask Us");
        app.AddRole("Admin", "Admin");
        app.AddRole("Host", "Host");
        app.AddRole("CoHost", "Co-Host");
        app.AddRole("Speaker", "Speaker");
        return app;
    }
}
