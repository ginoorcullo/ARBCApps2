using Conference.Api.Authentication;
using Conference.Api.Contracts.Display;
using Conference.Api.Http;
using Conference.Application.Display;
using Conference.Application.Display.GetDisplay;
using Conference.Application.Display.GetDisplaySwitch;
using Conference.Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Conference.Api.Controllers;

/// <summary>
/// The venue display (contracts/questions-api.md). A host turns the switch live or off from their own device; the
/// display screen, signed in as an Admin on another device, polls <c>GET /api/conference/display</c> every 2 seconds
/// (research R9). Nothing is cached, so each poll sees the latest saved state (FR-024).
/// </summary>
/// <param name="sender">Sends commands and queries to their handlers.</param>
[ApiController]
[Route("api/conference/[controller]")]
public class DisplayController(ISender sender) : ControllerBase
{
    /// <summary>What the display shows: the question at position 1 while live, otherwise nothing. Admins only.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the display content; 401 when not signed in; 403 for non-Admins.</returns>
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [HttpGet]
    [ProducesResponseType(typeof(DisplayResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DisplayResponse>> GetDisplay(CancellationToken cancellationToken)
    {
        Result<DisplayDto> result = await sender.Send(new GetDisplayQuery(), cancellationToken);

        return result.IsSuccess ? Ok(DisplayResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Whether the display is live. Co-Hosts, Hosts and Admins: the host screen marks the on-screen question (feature 015).
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the switch position; 401; 403.</returns>
    [Authorize(Policy = AuthPolicies.CoHostOrAbove)]
    [HttpGet("switch")]
    [ProducesResponseType(typeof(DisplaySwitchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DisplaySwitchResponse>> GetDisplaySwitch(CancellationToken cancellationToken)
    {
        Result<DisplaySwitchDto> result = await sender.Send(new GetDisplaySwitchQuery(), cancellationToken);

        return result.IsSuccess ? Ok(DisplaySwitchResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>Turns the display live or off. Setting the current value again changes nothing. Hosts and Admins.</summary>
    /// <param name="request">The new position.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the switch position; 400 when <c>isLive</c> is missing; 401; 403; 409 when the queue changed at the same moment.</returns>
    [Authorize(Policy = AuthPolicies.HostOrAdmin)]
    [HttpPut("switch")]
    [ProducesResponseType(typeof(DisplaySwitchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DisplaySwitchResponse>> SetDisplaySwitch(SetDisplaySwitchRequest request, CancellationToken cancellationToken)
    {
        Result<DisplaySwitchDto> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? Ok(DisplaySwitchResponse.From(result.Value)) : this.ToProblem(result.Error);
    }
}
