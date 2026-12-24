using FluentValidation;

namespace Conference.Application.Auth.Refresh;

/// <summary>Shape checks for <see cref="RefreshTokenCommand"/>.</summary>
public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    /// <summary>Creates the rules.</summary>
    public RefreshTokenCommandValidator()
    {
        RuleFor(command => command.RefreshToken).ValidSecret();
    }
}
