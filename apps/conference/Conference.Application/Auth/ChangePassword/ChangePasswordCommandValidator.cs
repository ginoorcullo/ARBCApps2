using Conference.Domain.Users;
using FluentValidation;

namespace Conference.Application.Auth.ChangePassword;

/// <summary>Shape checks for <see cref="ChangePasswordCommand"/>; both problems are reported at once.</summary>
public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    /// <summary>Creates the rules.</summary>
    public ChangePasswordCommandValidator()
    {
        // Only a cap on the current password: oversize input is refused before the slow hash runs.
        RuleFor(command => command.CurrentPassword).NotEmpty().MaximumLength(PasswordRules.MaxLength);
        RuleFor(command => command.NewPassword).ValidPassword();
    }
}
