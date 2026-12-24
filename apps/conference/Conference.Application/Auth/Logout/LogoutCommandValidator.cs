using FluentValidation;

namespace Conference.Application.Auth.Logout;

/// <summary>Shape checks for <see cref="LogoutCommand"/>.</summary>
public sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    /// <summary>Creates the rules.</summary>
    public LogoutCommandValidator()
    {
        RuleFor(command => command.RefreshToken).ValidSecret();
    }
}
