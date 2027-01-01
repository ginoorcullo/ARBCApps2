using FluentValidation;

namespace Identity.Application.Accounts.SetAccountActive;

/// <summary>Shape checks for <see cref="SetAccountActiveCommand"/>.</summary>
public sealed class SetAccountActiveCommandValidator : AbstractValidator<SetAccountActiveCommand>
{
    /// <summary>Creates the rules.</summary>
    public SetAccountActiveCommandValidator()
    {
        RuleFor(command => command.IsActive).NotNull().WithMessage("IsActive must be true or false.");
    }
}
