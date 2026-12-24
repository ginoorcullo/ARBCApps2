using Conference.Domain.Users;
using FluentValidation;

namespace Conference.Application.Auth.Login;

/// <summary>
/// Shape checks for <see cref="LoginCommand"/>. Oversize input is refused before any lookup or slow hash runs.
/// </summary>
public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    /// <summary>Creates the rules.</summary>
    public LoginCommandValidator()
    {
        RuleFor(command => command.Login).NotEmpty().MaximumLength(User.MaxEmailLength);
        RuleFor(command => command.Password).NotEmpty().MaximumLength(PasswordRules.MaxLength);
    }
}
