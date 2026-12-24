using Conference.Application.Auth.Logout;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/conference/auth/logout</c>.</summary>
/// <param name="RefreshToken">Any refresh token of the session to end.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record LogoutRequest(string? RefreshToken)
{
    /// <summary>Turns the request into its command. A missing token becomes empty, so the validator reports it.</summary>
    /// <returns>The command.</returns>
    public LogoutCommand ToCommand() => new(RefreshToken ?? string.Empty);
}
