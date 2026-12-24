using FluentValidation;

namespace Conference.Application.Auth.CreateFirstAdmin;

/// <summary>The same field rules as signup, so the first Admin follows the account rules.</summary>
public sealed class CreateFirstAdminCommandValidator : AbstractValidator<CreateFirstAdminCommand>
{
    /// <summary>Creates the rules.</summary>
    public CreateFirstAdminCommandValidator()
    {
        RuleFor(command => command.FirstName).ValidName();
        RuleFor(command => command.LastName).ValidName();
        RuleFor(command => command.Email).ValidEmail();
        RuleFor(command => command.Username).ValidName();
        RuleFor(command => command.Password).ValidPassword();
    }
}
