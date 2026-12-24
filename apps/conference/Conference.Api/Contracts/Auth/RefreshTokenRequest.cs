using Conference.Application.Auth.Refresh;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/conference/auth/refresh-token</c>.</summary>
/// <param name="RefreshToken">The refresh token from sign-in or the previous refresh.</param>
/// <remarks>
/// Nullable, so a missing field reaches the validator (camelCase field name, <c>Validation.Failed</c> code)
/// instead of the framework's own 400 for a non-nullable property.
/// </remarks>
public sealed record RefreshTokenRequest(string? RefreshToken)
{
    /// <summary>Turns the request into its command. A missing token becomes empty, so the validator reports it.</summary>
    /// <returns>The command.</returns>
    public RefreshTokenCommand ToCommand() => new(RefreshToken ?? string.Empty);
}
