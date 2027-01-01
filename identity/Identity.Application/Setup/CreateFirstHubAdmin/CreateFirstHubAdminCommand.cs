using MediatR;
using Shared.Domain;

namespace Identity.Application.Setup.CreateFirstHubAdmin;

/// <summary>
/// Makes sure the hub has a first admin, because only a hub admin can create accounts. Run by the <c>first-hub-admin</c>
/// command. Does nothing when there already is one.
/// </summary>
/// <param name="Username">An existing account's username, or the one for a new account.</param>
/// <param name="FirstName">First name. This and everything below is only used for a new account.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email.</param>
/// <param name="Password">The initial password; stored hashed.</param>
public sealed record CreateFirstHubAdminCommand(
    string Username,
    string FirstName,
    string LastName,
    string Email,
    string Password) : IRequest<Result<FirstHubAdminOutcome>>;

/// <summary>What <see cref="CreateFirstHubAdminCommand"/> did.</summary>
public enum FirstHubAdminOutcome
{
    /// <summary>A new account was created, with the role.</summary>
    AccountCreated = 0,

    /// <summary>An existing account got the role. Its password and other roles are unchanged.</summary>
    RoleGivenToExistingAccount = 1,

    /// <summary>There already was a hub admin, so nothing changed.</summary>
    AlreadyExists = 2,
}
