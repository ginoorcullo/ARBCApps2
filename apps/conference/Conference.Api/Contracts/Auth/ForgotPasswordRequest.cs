using Conference.Application.Auth.ForgotPassword;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/conference/auth/forgot-password</c>.</summary>
/// <param name="Email">The account's email.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record ForgotPasswordRequest(string? Email)
{
    /// <summary>Turns the request into its command. A missing email becomes empty, so the validator reports it.</summary>
    /// <returns>The command.</returns>
    public ForgotPasswordCommand ToCommand() => new(Email ?? string.Empty);
}
