using Conference.Domain.Common;
using MediatR;

namespace Conference.Application.Auth.CreateFirstAdmin;

/// <summary>
/// Creates the first Admin account, only when no Admin exists yet (FR-003a). Run by the <c>seed-admin</c> command.
/// </summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Username">Username.</param>
/// <param name="Password">The initial password; stored hashed.</param>
public sealed record CreateFirstAdminCommand(string FirstName, string LastName, string Email, string Username, string Password)
    : IRequest<Result<FirstAdminOutcome>>;

/// <summary>What the seed-admin command did.</summary>
public enum FirstAdminOutcome
{
    /// <summary>An Admin account was created.</summary>
    Created = 0,

    /// <summary>An Admin already existed, so nothing was created.</summary>
    AlreadyExists = 1,
}
