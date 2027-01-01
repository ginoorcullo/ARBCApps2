using Identity.Application.Auth.Login;

namespace Identity.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/identity/auth/login</c>.</summary>
/// <param name="Login">Email or username.</param>
/// <param name="Password">The password.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record LoginRequest(string? Login, string? Password)
{
    /// <summary>Turns the request into its command.</summary>
    /// <returns>The command.</returns>
    public LoginCommand ToCommand() => new(Login ?? string.Empty, Password ?? string.Empty);
}
