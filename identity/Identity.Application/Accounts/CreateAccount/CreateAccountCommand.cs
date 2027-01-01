using MediatR;
using Shared.Domain;

namespace Identity.Application.Accounts.CreateAccount;

/// <summary>A hub admin creates an account for someone, with the roles they need.</summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Email; must not be in use, ignoring letter case.</param>
/// <param name="Username">Username; must not be taken, ignoring letter case.</param>
/// <param name="Password">The first password; stored hashed.</param>
/// <param name="Roles">A role per app, by the app's code. Empty gives an account that can't open any app yet.</param>
public sealed record CreateAccountCommand(
    string FirstName,
    string LastName,
    string Email,
    string Username,
    string Password,
    IReadOnlyDictionary<string, string> Roles) : IRequest<Result<AccountDto>>;
