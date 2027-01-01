using Identity.Api.Authentication;
using Identity.Api.Contracts.Apps;
using Identity.Application.Apps;
using Identity.Application.Apps.ListApps;
using Identity.Application.People;
using Identity.Application.People.ListPeople;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Api;
using Shared.Domain;

namespace Identity.Api.Controllers;

/// <summary>
/// The hub's apps, and who is in them. Each action has its own rule about who may call it, because the two are for different
/// people.
/// </summary>
/// <param name="sender">Sends queries to their handlers.</param>
[ApiController]
[Route("api/identity/[controller]")]
public class AppsController(ISender sender) : ControllerBase
{
    /// <summary>Lists every app with its roles, for a hub admin who is about to give one.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the apps; 401 when not signed in; 403 for anyone but a hub admin.</returns>
    [Authorize(Policy = AuthPolicies.HubAdminOnly)]
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AppResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AppResponse>>> ListApps(CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AppDto>> result = await sender.Send(new ListAppsQuery(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.Select(AppResponse.From).ToList()) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Lists who has one role in an app, by ID and name. For anyone with a role in that app, which the handler checks. Being
    /// a hub admin isn't enough.
    /// </summary>
    /// <param name="app">The app's code.</param>
    /// <param name="role">The role's name, for example "Speaker".</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the people, sorted by last then first name, without accounts that are turned off; 400 for a missing or unknown
    /// role; 401 when not signed in; 403 without a role in that app.
    /// </returns>
    [Authorize]
    [HttpGet("{app}/people")]
    [ProducesResponseType(typeof(IReadOnlyList<PersonResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<PersonResponse>>> ListPeople(
        string app,
        [FromQuery] string? role,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PersonDto>> result =
            await sender.Send(new ListPeopleQuery(app, role ?? string.Empty), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.Select(PersonResponse.From).ToList()) : this.ToProblem(result.Error);
    }
}
