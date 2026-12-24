using Conference.Domain.Common;
using Conference.Domain.References;
using MediatR;

namespace Conference.Application.Auth.Signup;

/// <summary>
/// An Admin creates a Speaker, Co-Host, Host or Admin account (FR-001 to FR-003; Co-Host from feature 015, Speaker from
/// feature 016).
/// </summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email; must not be in use, ignoring letter case.</param>
/// <param name="Username">Username; must not be taken, ignoring letter case.</param>
/// <param name="Password">The initial password; stored hashed.</param>
/// <param name="AccessLevel">"Speaker", "CoHost", "Host" or "Admin", ignoring letter case.</param>
public sealed record SignupCommand(
    string FirstName,
    string LastName,
    string Email,
    string Username,
    string Password,
    string AccessLevel) : IRequest<Result<UserProfileDto>>
{
    /// <summary>
    /// Reads the access levels signup may grant. Only the names count: <see cref="Enum.TryParse{TEnum}(string, bool, out TEnum)"/>
    /// would also accept "1" or "3", which would let a number pick Admin or Guest. Speaker is accepted since feature 016,
    /// which defines what a Speaker may do (lifting feature 015's FR-016).
    /// </summary>
    /// <param name="accessLevel">The requested level.</param>
    /// <returns>
    /// <see cref="AccessId.Speaker"/>, <see cref="AccessId.CoHost"/>, <see cref="AccessId.Host"/> or
    /// <see cref="AccessId.Admin"/>, or <see langword="null"/> for anything else.
    /// </returns>
    internal static AccessId? ParseAccessLevel(string? accessLevel) =>
        string.Equals(accessLevel, nameof(AccessId.Speaker), StringComparison.OrdinalIgnoreCase) ? AccessId.Speaker
        : string.Equals(accessLevel, nameof(AccessId.CoHost), StringComparison.OrdinalIgnoreCase) ? AccessId.CoHost
        : string.Equals(accessLevel, nameof(AccessId.Host), StringComparison.OrdinalIgnoreCase) ? AccessId.Host
        : string.Equals(accessLevel, nameof(AccessId.Admin), StringComparison.OrdinalIgnoreCase) ? AccessId.Admin
        : null;
}
