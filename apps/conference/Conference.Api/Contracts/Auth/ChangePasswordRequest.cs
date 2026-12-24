using Conference.Application.Auth.ChangePassword;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/conference/auth/change-password</c>.</summary>
/// <param name="CurrentPassword">The password in use now.</param>
/// <param name="NewPassword">The new password.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword)
{
    /// <summary>Turns the request into its command. Missing fields become empty, so the validator reports them.</summary>
    /// <returns>The command.</returns>
    public ChangePasswordCommand ToCommand() => new(CurrentPassword ?? string.Empty, NewPassword ?? string.Empty);
}
