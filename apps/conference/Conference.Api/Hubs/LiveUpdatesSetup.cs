using Conference.Application.Abstractions;

namespace Conference.Api.Hubs;

/// <summary>
/// Names and registration for live updates (feature 014, research R1, R2): the hub's path, its groups, and the query
/// parameters a screen connects with.
/// </summary>
public static class LiveUpdatesSetup
{
    /// <summary>Where the questions hub is mapped.</summary>
    public const string HubPath = "/hubs/conference/questions";

    /// <summary>The only path segment where an access token may come from the query string (research R4).</summary>
    public const string HubsSegment = "/hubs";

    /// <summary>The group for <c>/host</c> and Display control: every signal.</summary>
    public const string HostsGroup = "hosts";

    /// <summary>The group for the display window: queue and display switch signals only (spec FR-006).</summary>
    public const string DisplayGroup = "display";

    /// <summary>The query parameter a screen names itself with: <c>host</c> or <c>display</c>.</summary>
    public const string ScreenQueryKey = "screen";

    /// <summary>The query parameter SignalR's browser client puts the access token in.</summary>
    public const string AccessTokenQueryKey = "access_token";

    /// <summary>
    /// The group for a screen. Only <c>display</c> joins <see cref="DisplayGroup"/>; anything else, or nothing, is a
    /// host screen. Harmless either way: both groups need a Host or Admin token and get the same payload.
    /// </summary>
    /// <param name="screen">The <c>screen</c> query value, if any.</param>
    /// <returns>The group name.</returns>
    public static string GroupFor(string? screen) =>
        string.Equals(screen, "display", StringComparison.OrdinalIgnoreCase) ? DisplayGroup : HostsGroup;

    /// <summary>
    /// Adds SignalR and the notifier the command handlers call. The keep-alive defaults (the server pings every 15 s,
    /// clients time out after 30 s) stay: they must remain under Cloudflare's ~100 s idle limit (research R7, R11).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddLiveUpdates(this IServiceCollection services)
    {
        services.AddSignalR();
        // A singleton: IHubContext is one, and the notifier holds no state.
        services.AddSingleton<IQuestionsChangedNotifier, HubQuestionsChangedNotifier>();
        return services;
    }
}
