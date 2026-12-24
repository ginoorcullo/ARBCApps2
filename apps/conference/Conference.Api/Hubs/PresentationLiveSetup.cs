using Conference.Application.Abstractions;

namespace Conference.Api.Hubs;

/// <summary>Names and registration for the presentation hub (feature 016, research R6).</summary>
public static class PresentationLiveSetup
{
    /// <summary>
    /// Where the presentation hub is mapped. It must stay under <see cref="LiveUpdatesSetup.HubsSegment"/>: only there
    /// is an access token read from the query string, and only there does the <c>Origin</c> check run.
    /// </summary>
    public const string HubPath = LiveUpdatesSetup.HubsSegment + "/conference/presentation";

    /// <summary>Adds the notifier the presentation handlers call. SignalR itself is added by <c>AddLiveUpdates</c>.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddPresentationLive(this IServiceCollection services)
    {
        // A singleton: IHubContext is one, and the notifier holds no state.
        services.AddSingleton<IPresentationChangedNotifier, HubPresentationChangedNotifier>();
        return services;
    }
}
