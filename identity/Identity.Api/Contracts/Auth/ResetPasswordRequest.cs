using Identity.Application.Auth.ResetPassword;

namespace Identity.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/identity/auth/reset-password</c>.</summary>
/// <param name="Code">The code the person received.</param>
/// <param name="NewPassword">The new password.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record ResetPasswordRequest(string? Code, string? NewPassword)
{
    /// <summary>Turns the request into its command. Missing fields become empty, so the validator reports them.</summary>
    /// <returns>The command.</returns>
    public ResetPasswordCommand ToCommand() => new(Code ?? string.Empty, NewPassword ?? string.Empty);
}
