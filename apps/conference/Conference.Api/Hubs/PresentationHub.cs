using Conference.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Conference.Api.Hubs;

/// <summary>
/// Tells open presentation screens and Speaker pages what's on screen (feature 016, contracts/presentation-hub.md).
/// Speakers and Admins may connect; clients only listen. There are no groups: every connection gets every message.
/// </summary>
/// <remarks>
/// A second hub rather than a group on <see cref="QuestionsHub"/>, because a Speaker must stay refused there (FR-003).
/// The message carries the screen state itself, which every client allowed here may see anyway (research R6). It sits
/// under <c>/hubs/</c>, so the query-string token and the <c>Origin</c> check already cover it.
/// </remarks>
[Authorize(Policy = AuthPolicies.SpeakerOrAdmin)]
public sealed class PresentationHub : Hub<IPresentationClient>;
