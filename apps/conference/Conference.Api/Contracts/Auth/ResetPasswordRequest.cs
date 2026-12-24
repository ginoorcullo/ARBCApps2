using Conference.Application.Auth.ResetPassword;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/conference/auth/reset-password</c>.</summary>
/// <param name="Code">The code from forgot-password.</param>
/// <param name="NewPassword">The new password.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record ResetPasswordRequest(string? Code, string? NewPassword)
{
    /// <summary>Turns the request into its command. Missing fields become empty, so the validator reports them.</summary>
    /// <returns>The command.</returns>
    public ResetPasswordCommand ToCommand() => new(Code ?? string.Empty, NewPassword ?? string.Empty);
}
