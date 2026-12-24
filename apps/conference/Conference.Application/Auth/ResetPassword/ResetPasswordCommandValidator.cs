using FluentValidation;

namespace Conference.Application.Auth.ResetPassword;

/// <summary>Shape checks for <see cref="ResetPasswordCommand"/>; both problems are reported at once.</summary>
public sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    /// <summary>Creates the rules.</summary>
    public ResetPasswordCommandValidator()
    {
        RuleFor(command => command.Code).ValidSecret();
        RuleFor(command => command.NewPassword).ValidPassword();
    }
}
