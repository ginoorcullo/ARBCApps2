using Conference.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Conference.Api.Hubs;

/// <summary>
/// Tells open host screens and display windows that something changed (feature 014, contracts/questions-hub.md).
/// Clients only listen: the hub has no methods to call. Co-Hosts, Hosts and Admins may connect (feature 015); the
/// signals carry no question data, so a Co-Host learns nothing it can't already read.
/// </summary>
/// <remarks>
/// Each connection joins one group, from its <c>screen</c> query value, every time it connects. A reconnect is a new
/// connection, so it rejoins by itself, and nothing held in memory has to survive a restart (research R2).
/// </remarks>
[Authorize(Policy = AuthPolicies.CoHostOrAbove)]
public sealed class QuestionsHub : Hub<IQuestionsClient>
{
    /// <inheritdoc />
    public override async Task OnConnectedAsync()
    {
        string? screen = Context.GetHttpContext()?.Request.Query[LiveUpdatesSetup.ScreenQueryKey].ToString();
        await Groups.AddToGroupAsync(Context.ConnectionId, LiveUpdatesSetup.GroupFor(screen), Context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}
