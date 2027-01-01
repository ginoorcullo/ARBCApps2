using FluentValidation;
using Identity.Application.Auth;

namespace Identity.Application.Accounts.CreateAccount;

/// <summary>
/// Checks every field, so all problems are reported at once. Whether the roles exist is checked by the handler, because that
/// needs the database.
/// </summary>
public sealed class CreateAccountCommandValidator : AbstractValidator<CreateAccountCommand>
{
    /// <summary>Creates the rules.</summary>
    public CreateAccountCommandValidator()
    {
        RuleFor(command => command.FirstName).ValidName();
        RuleFor(command => command.LastName).ValidName();
        RuleFor(command => command.Email).ValidEmail();
        RuleFor(command => command.Username).ValidName();
        RuleFor(command => command.Password).ValidPassword();
    }
}
