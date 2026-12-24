using Conference.Api.Authentication;
using Conference.Api.Contracts.Auth;
using Conference.Api.Http;
using Conference.Application.Auth;
using Conference.Application.Auth.GetCurrentUser;
using Conference.Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Conference.Api.Controllers;

/// <summary>
/// Authentication operations (contracts/auth-api.md). Each action binds the request, sends one command or query
/// through MediatR, and maps the <see cref="Result"/> to a response.
/// </summary>
/// <param name="sender">Sends commands and queries to their handlers.</param>
[ApiController]
[Route("api/conference/[controller]")]
public class AuthController(ISender sender) : ControllerBase
{
    /// <summary>Creates a Host or Admin account. Admins only.</summary>
    /// <param name="request">The new account's details and access level.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 201 with the new profile; 400 for invalid input; 401 when not signed in; 403 for non-Admins;
    /// 409 when the email or username is already used.
    /// </returns>
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [HttpPost("signup")]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserProfileResponse>> Signup(SignupRequest request, CancellationToken cancellationToken)
    {
        Result<UserProfileDto> result = await sender.Send(request.ToCommand(), cancellationToken);

        // 201 without a Location header: there is no GET-by-id for users yet.
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, UserProfileResponse.From(result.Value))
            : this.ToProblem(result.Error);
    }

    /// <summary>Verifies credentials and starts a session.</summary>
    /// <param name="request">Email or username, and password.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>200 with the tokens; 400 for invalid input; 401 for wrong credentials or a locked account.</returns>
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

    /// <summary>Changes the signed-in user's password. Other sessions end; this one keeps working.</summary>
    /// <param name="request">The current and the new password.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// 204 on success; 400 for invalid input, a wrong current password or an unchanged password; 401 when not
    /// signed in; 429 while the account is locked.
    /// </returns>
    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        Result result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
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

    /// <summary>Exchanges a refresh token for a new token pair. The old refresh token stops working.</summary>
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

    /// <summary>
    /// Sends a reset code to the account's email. The answer is the same whether or not the email exists, so it
    /// can't be used to find accounts.
    /// </summary>
    /// <param name="request">The email.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>202 with no body, always; 400 for a malformed email.</returns>
    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        Result result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? Accepted() : this.ToProblem(result.Error);
    }

    /// <summary>Sets a new password with a reset code. Every session of the account ends.</summary>
    /// <param name="request">The code and the new password.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>204 on success; 400 for invalid input or a code that is unknown, used, cancelled or expired.</returns>
    [AllowAnonymous]
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        Result result = await sender.Send(request.ToCommand(), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    /// <summary>Returns the signed-in user's profile.</summary>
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
