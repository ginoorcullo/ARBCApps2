using Identity.Api.Contracts.Auth;
using Identity.Application.Auth;
using Identity.Application.Auth.GetCurrentUser;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Api;
using Shared.Domain;

namespace Identity.Api.Controllers;

/// <summary>
/// Signing in to the hub and out of it. Each action binds the request, sends one command or query through MediatR, and
/// maps the <see cref="Result"/> to a response.
/// </summary>
/// <param name="sender">Sends commands and queries to their handlers.</param>
[ApiController]
[Route("api/identity/[controller]")]
public class AuthController(ISender sender) : ControllerBase
{
    /// <summary>Verifies credentials and starts a session.</summary>
    /// <param name="request">Email or username, and password.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 200 with the tokens; 400 for invalid input; 401 for wrong credentials or an account that is locked or turned off.
    /// </returns>
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthTokensResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokensResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        Result<AuthTokens> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? Ok(AuthTokensResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Ends the session the refresh token belongs to. Anonymous on purpose, so a client whose access token already
    /// expired can still sign out.
    /// </summary>
    /// <param name="request">Any refresh token of the session.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204, also for an unknown or already-revoked token; 400 for a missing or oversize token.</returns>
    [AllowAnonymous]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Logout(LogoutRequest request, CancellationToken cancellationToken)
    {
        Result result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>
    /// Exchanges a refresh token for a new token pair with the person's current roles. The old refresh token stops
    /// working.
    /// </summary>
    /// <param name="request">The refresh token.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the new tokens; 400 for a missing or oversize token; 401 when the session has ended.</returns>
    [AllowAnonymous]
    [HttpPost("refresh-token")]
    [ProducesResponseType(typeof(AuthTokensResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokensResponse>> RefreshToken(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        Result<AuthTokens> result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? Ok(AuthTokensResponse.From(result.Value)) : this.ToProblem(result.Error);
    }

    /// <summary>Returns the signed-in user's profile, with their role in each app.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the profile; 401 when not signed in or the account no longer exists.</returns>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileResponse>> GetCurrentUser(CancellationToken cancellationToken)
    {
        Result<UserProfileDto> result = await sender.Send(new GetCurrentUserQuery(), cancellationToken);

        return result.IsSuccess ? Ok(UserProfileResponse.From(result.Value)) : this.ToProblem(result.Error);
    }
}
