using Conference.Application.Auth.Signup;

namespace Conference.Api.Contracts.Auth;

/// <summary>Body of <c>POST /api/conference/auth/signup</c>.</summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Password">The initial password.</param>
/// <param name="AccessLevel">"Speaker", "CoHost", "Host" or "Admin" (case ignored; Speaker since feature 016). Guest and numbers are refused.</param>
/// <remarks>Nullable for the same reason as <see cref="RefreshTokenRequest"/>.</remarks>
public sealed record SignupRequest(
    string? FirstName,
    string? LastName,
    string? Email,
    string? Username,
    string? Password,
    string? AccessLevel)
{
    /// <summary>Turns the request into its command. Missing fields become empty, so the validator reports them.</summary>
    /// <returns>The command.</returns>
    public SignupCommand ToCommand() => new(
        FirstName ?? string.Empty,
        LastName ?? string.Empty,
        Email ?? string.Empty,
        Username ?? string.Empty,
        Password ?? string.Empty,
        AccessLevel ?? string.Empty);
}
