using FluentValidation;

namespace Conference.Application.Auth.ForgotPassword;

/// <summary>Shape checks for <see cref="ForgotPasswordCommand"/>: the same email rule as signup.</summary>
public sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    /// <summary>Creates the rules.</summary>
    public ForgotPasswordCommandValidator()
    {
        RuleFor(command => command.Email).ValidEmail();
    }
}
