using FluentValidation;
using Identity.Application.Abstractions.Persistence;
using Identity.Application.Auth;

namespace Identity.Application.Setup.CreateFirstHubAdmin;

/// <summary>
/// Asks only for what will be used: nothing when a hub admin exists, the username for an existing account, and everything
/// for a new one. It looks in the database, so one run can name every missing setting.
/// </summary>
public sealed class CreateFirstHubAdminCommandValidator : AbstractValidator<CreateFirstHubAdminCommand>
{
    /// <summary>Creates the rules.</summary>
    /// <param name="users">Account lookups.</param>
    public CreateFirstHubAdminCommandValidator(IUserRepository users)
    {
        WhenAsync(async (_, cancellationToken) => !await users.AnyHubAdminAsync(cancellationToken), () =>
        {
            RuleFor(command => command.Username).ValidName();

            WhenAsync(
                async (command, cancellationToken) =>
                    !await users.UsernameExistsAsync(command.Username.Trim(), cancellationToken),
                () =>
                {
                    RuleFor(command => command.FirstName).ValidName();
                    RuleFor(command => command.LastName).ValidName();
                    RuleFor(command => command.Email).ValidEmail();
                    RuleFor(command => command.Password).ValidPassword();
                });
        });
    }
}
