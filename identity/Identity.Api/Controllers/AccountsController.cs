using Identity.Api.Authentication;
using Identity.Api.Contracts.Accounts;
using Identity.Application.Accounts;
using Identity.Application.Accounts.CreateResetCode;
using Identity.Application.Accounts.ListAccounts;
using Identity.Application.Accounts.RemoveRole;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Api;
using Shared.Domain;

namespace Identity.Api.Controllers;

/// <summary>
/// Accounts and their roles, for hub admins only. The policy is on the controller, so an action added later has it too. A
/// change reaches the apps when the person's session renews, at most 15 minutes later.
/// </summary>
/// <param name="sender">Sends commands and queries to their handlers.</param>
[ApiController]
[Authorize(Policy = AuthPolicies.HubAdminOnly)]
[Route("api/identity/[controller]")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public class AccountsController(ISender sender) : ControllerBase
{
    /// <summary>Lists every account, turned on or off, with its role in each app.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the accounts, sorted by last then first name.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AccountResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> ListAccounts(CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<AccountDto>> result = await sender.Send(new ListAccountsQuery(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value.Select(AccountResponse.From).ToList()) : this.ToProblem(result.Error);
    }

    /// <summary>Creates an account for someone, who can sign in with it right away.</summary>
    /// <param name="request">Name, email, username, first password, and a role per app.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>201 with the account; 400 for invalid input or an unknown role; 409 when the email or username is taken.</returns>
    [HttpPost]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> CreateAccount(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        Result<AccountDto> result = await sender.Send(request.ToCommand(), cancellationToken);

        // 201 without a Location header: there is no address for one account.
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, AccountResponse.From(result.Value))
            : this.ToProblem(result.Error);
    }

    /// <summary>Gives someone a role in an app. It replaces the role they had there.</summary>
    /// <param name="id">The account.</param>
    /// <param name="app">The app's code.</param>
    /// <param name="request">The role.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the account; 400 for a missing or unknown role; 404 for an unknown account; 409 when someone else changed the
    /// same role at the same moment.
    /// </returns>
    [HttpPut("{id:guid}/roles/{app}")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> GiveRole(
        Guid id,
        string app,
        GiveRoleRequest request,
        CancellationToken cancellationToken)
    {
        Result<AccountDto> result = await sender.Send(request.ToCommand(id, app), cancellationToken);

        return result.IsSuccess ? Ok(AccountResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>Takes away someone's role in an app, and with it their access to that app.</summary>
    /// <param name="id">The account.</param>
    /// <param name="app">The app's code.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the account, also when there was no role; 404 for an unknown account; 409 for the last hub admin, or when
    /// someone else made such a change at the same moment.
    /// </returns>
    [HttpDelete("{id:guid}/roles/{app}")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> RemoveRole(Guid id, string app, CancellationToken cancellationToken)
    {
        Result<AccountDto> result = await sender.Send(new RemoveRoleCommand(id, app), cancellationToken);

        return result.IsSuccess ? Ok(AccountResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Turns an account off or on. Turning it off ends its sessions and cancels its reset codes; turning it on brings back
    /// the same roles.
    /// </summary>
    /// <param name="id">The account.</param>
    /// <param name="request">Whether it must be turned on.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the account; 400 for a missing value; 404 for an unknown account; 409 for the last hub admin, or when
    /// something else changed at the same moment.
    /// </returns>
    [HttpPut("{id:guid}/active")]
    [ProducesResponseType(typeof(AccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> SetAccountActive(
        Guid id,
        SetAccountActiveRequest request,
        CancellationToken cancellationToken)
    {
        Result<AccountDto> result = await sender.Send(request.ToCommand(id), cancellationToken);

        return result.IsSuccess ? Ok(AccountResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Creates a one-time code with which someone can set a new password. The answer is the only place where the code can be
    /// seen, so nothing on the way may keep a copy of it.
    /// </summary>
    /// <param name="id">The account.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>201 with the code; 404 for an unknown account; 409 for an account that is turned off.</returns>
    [HttpPost("{id:guid}/reset-code")]
    [ResponseCache(NoStore = true)]
    [ProducesResponseType(typeof(ResetCodeResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ResetCodeResponse>> CreateResetCode(Guid id, CancellationToken cancellationToken)
    {
        Result<ResetCodeDto> result = await sender.Send(new CreateResetCodeCommand(id), cancellationToken);

        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, ResetCodeResponse.From(result.Value))
            : this.ToProblem(result.Error);
    }
}
