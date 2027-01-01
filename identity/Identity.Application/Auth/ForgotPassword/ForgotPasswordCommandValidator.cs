using FluentValidation;

namespace Identity.Application.Auth.ForgotPassword;

/// <summary>Shape checks for <see cref="ForgotPasswordCommand"/>: the same email rule as for a new account.</summary>
public sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    /// <summary>Creates the rules.</summary>
    public ForgotPasswordCommandValidator()
    {
        RuleFor(command => command.Email).ValidEmail();
    }
}
