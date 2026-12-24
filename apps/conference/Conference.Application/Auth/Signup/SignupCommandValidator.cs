using Conference.Domain.Users;
using FluentValidation;

namespace Conference.Application.Auth.Signup;

/// <summary>Checks every signup field, so all problems are reported at once (FR-004).</summary>
public sealed class SignupCommandValidator : AbstractValidator<SignupCommand>
{
    /// <summary>Creates the rules.</summary>
    public SignupCommandValidator()
    {
        RuleFor(command => command.FirstName).ValidName();
        RuleFor(command => command.LastName).ValidName();
        RuleFor(command => command.Email).ValidEmail();
        RuleFor(command => command.Username).ValidName();
        RuleFor(command => command.Password).ValidPassword();

        // The dotted error code lets ValidationBehavior keep Auth.AccessLevelNotAllowed when this is the only problem.
        RuleFor(command => command.AccessLevel)
            .Must(accessLevel => SignupCommand.ParseAccessLevel(accessLevel) is not null)
            .WithErrorCode(AuthErrors.AccessLevelNotAllowed.Code)
            .WithMessage(AuthErrors.AccessLevelNotAllowed.Message);
    }
}
